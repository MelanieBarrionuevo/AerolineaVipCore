using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using MoldeMVC_Core.Utilitarios.Services;

namespace MoldeMVC_Core.Controllers
{
    // Recorrido del cliente: 1 Asientos · 2 Pasajeros · 3 Reserva · 4 Pago,
    // confirmacion, «Mis reservas» y cancelacion. Requiere sesion; cada cliente ve SOLO sus reservas
    // (se filtra siempre por el usuario autenticado, nunca por un dato de la URL).
    [Authorize]
    public class MiReservaController : Controller
    {
        // Contexto de MongoDB (Scoped): un IMongoCollection por coleccion; usa el MongoClient Singleton
        private readonly AerolineaMongoContext _context;
        private readonly ServicioViaje _viaje;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly ILogger<MiReservaController> _logger;

        public MiReservaController(AerolineaMongoContext context, ServicioViaje viaje, UserManager<IdentityUser> userManager, ILogger<MiReservaController> logger)
        {
            _context = context;
            _viaje = viaje;
            _userManager = userManager;
            _logger = logger;
        }

        // ======================= MIS RESERVAS =======================

        // GET: MiReserva?desde=...&hasta=...&estado=PENDIENTE&pagina=1
        public async Task<IActionResult> Index(DateTime? desde, DateTime? hasta, string? estado, int pagina = 1)
        {
            const int porPagina = 10;
            var reservas = new List<Reserva>();
            try
            {
                await _viaje.ExpirarVencidasAsync();
                if (desde != null && hasta != null && hasta < desde)
                {
                    ModelState.AddModelError("hasta", "«Hasta» no puede ser anterior a «Desde».");
                }

                var usuarioId = _userManager.GetUserId(User)!;
                reservas = await _context.Reservas
                    .Find(r => r.usuarioId == usuarioId)
                    .SortByDescending(r => r.fechaCreacion)
                    .ToListAsync();
                await _viaje.CompletarAsync(reservas);

                ViewData["TieneReservas"] = reservas.Count > 0;
                if (!string.IsNullOrEmpty(estado))
                {
                    reservas = reservas.Where(r => r.estado == estado).ToList();
                }
                if (ModelState.IsValid)
                {
                    // Filtro por la fecha del primer vuelo de la reserva
                    if (desde != null) reservas = reservas.Where(r => r.Asignaciones.Any(a => a.Vuelo != null && a.Vuelo.fechaOperacion.Date >= desde.Value.Date)).ToList();
                    if (hasta != null) reservas = reservas.Where(r => r.Asignaciones.Any(a => a.Vuelo != null && a.Vuelo.fechaOperacion.Date <= hasta.Value.Date)).ToList();
                }
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al consultar las reservas del cliente.");
                TempData["Error"] = "No se pudieron consultar sus reservas. Intente de nuevo.";
            }

            var paginas = Math.Max(1, (int)Math.Ceiling(reservas.Count / (double)porPagina));
            pagina = Math.Clamp(pagina, 1, paginas);
            ViewData["Title"] = "Mis reservas";
            ViewData["Pagina"] = pagina;
            ViewData["Paginas"] = paginas;
            ViewData["Desde"] = desde?.ToString("yyyy-MM-dd");
            ViewData["Hasta"] = hasta?.ToString("yyyy-MM-dd");
            ViewData["Estado"] = estado;
            ViewBag.Estados = new SelectList(new[] { "PENDIENTE", "CONFIRMADA", "CANCELADA", "EXPIRADA" }, estado);
            return View(reservas.Skip((pagina - 1) * porPagina).Take(porPagina).ToList());
        }

        // ======================= SELECCION DE ASIENTOS (paso 1) =======================

        // GET: MiReserva/SeleccionAsiento?vuelos=ID1&vuelos=ID2&pasajeros=2
        public async Task<IActionResult> SeleccionAsiento(List<string> vuelos, int pasajeros = 1)
        {
            try
            {
                // Volver desde el paso 2: se usa la seleccion guardada en la sesion
                var seleccion = _viaje.LeerSeleccion();
                if (vuelos.Count == 0 && seleccion != null)
                {
                    vuelos = seleccion.VuelosIds;
                    pasajeros = seleccion.CantidadPasajeros;
                }
                if (vuelos.Count == 0 || vuelos.Count > 2 || pasajeros < 1 || pasajeros > 7)
                {
                    TempData["Error"] = "Elija primero un vuelo.";
                    return RedirectToAction("Index", "Busqueda");
                }

                var lista = await _viaje.CargarVuelosAsync(vuelos);
                // La venta de un vuelo se cierra unas horas antes de su salida
                var cierreVenta = AerolineaMongoContext.Ahora().AddHours(Reserva.HorasCierreVenta);
                if (lista.Count != vuelos.Count || lista.Any(v => !v.Comercializable || v.Salida < cierreVenta))
                {
                    TempData["Error"] = "Ese vuelo ya no está disponible para la venta.";
                    return RedirectToAction("Index", "Busqueda");
                }

                // Si la seleccion guardada es de otros vuelos, no se reutiliza
                if (seleccion != null && !seleccion.VuelosIds.SequenceEqual(vuelos))
                {
                    seleccion = null;
                }
                ViewData["Title"] = "Selección de asientos";
                ViewData["Pasajeros"] = pasajeros;
                ViewData["Previa"] = seleccion?.SeleccionPreviaTexto(lista) ?? "";
                ViewData["SinAsientos"] = Vuelo.FaltanAsientos(lista, pasajeros);
                return View(lista);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al cargar los asientos.");
                TempData["Error"] = "No se pudo cargar el plano de asientos. Intente de nuevo.";
                return RedirectToAction("Index", "Busqueda");
            }
        }

        // POST: MiReserva/SeleccionAsiento   asientos = "pasajero|tramo|numeroAsiento"
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SeleccionAsiento(List<string> vuelos, int pasajeros, List<string> asientos)
        {
            try
            {
                var lista = await _viaje.CargarVuelosAsync(vuelos);
                if (lista.Count == 0 || lista.Count != vuelos.Count || pasajeros < 1 || pasajeros > 7)
                {
                    return RedirectToAction("Index", "Busqueda");
                }

                var seleccion = Reserva.DesdeAsientos(asientos, lista, pasajeros);

                // Validacion del servidor: asientos existentes, libres y sin repetir
                var errores = _viaje.ValidarSeleccion(lista, seleccion, pasajeros);
                if (errores.Count > 0)
                {
                    // Se redibuja el plano con el estado real, conservando el resto de la seleccion
                    foreach (var e in errores) ModelState.AddModelError("", e);
                    ViewData["Title"] = "Selección de asientos";
                    ViewData["Pasajeros"] = pasajeros;
                    ViewData["Previa"] = seleccion.SeleccionPreviaTexto(lista);
                    ViewData["SinAsientos"] = Vuelo.FaltanAsientos(lista, pasajeros);
                    return View(lista);
                }

                // Pasajeros ya escritos: se conservan si la cantidad no cambio
                if (_viaje.LeerPasajeros().Count != pasajeros)
                {
                    _viaje.GuardarPasajeros(new List<Pasajero>());
                }
                _viaje.GuardarSeleccion(seleccion);
                return RedirectToAction(nameof(Pasajeros));
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al validar los asientos.");
                TempData["Error"] = "No se pudo comprobar la disponibilidad. Intente de nuevo.";
                return RedirectToAction("Index", "Busqueda");
            }
        }

        // ======================= DATOS DE LOS PASAJEROS (paso 2) =======================

        // GET: MiReserva/Pasajeros
        public async Task<IActionResult> Pasajeros()
        {
            try
            {
                var seleccion = _viaje.LeerSeleccion();
                if (seleccion == null)
                {
                    TempData["Error"] = "Seleccione primero los asientos.";
                    return RedirectToAction("Index", "Busqueda");
                }
                var cantidad = seleccion.CantidadPasajeros;
                var pasajeros = _viaje.LeerPasajeros();
                if (pasajeros.Count != cantidad)
                {
                    pasajeros = Enumerable.Range(1, cantidad).Select(_ => new Pasajero()).ToList();
                    // El primer pasajero se propone con los datos del titular de la cuenta
                    pasajeros[0].nombres = User.FindFirstValue(ClaimTypes.GivenName) ?? "";
                    pasajeros[0].apellidos = User.FindFirstValue(ClaimTypes.Surname) ?? "";
                    pasajeros[0].correo = (await _userManager.GetUserAsync(User))?.Email;
                }

                // Vuelos y asientos elegidos (para el resumen lateral)
                var vuelos = await _viaje.CargarVuelosAsync(seleccion.VuelosIds);
                if (vuelos.Count == 0)
                {
                    return RedirectToAction("Index", "Busqueda");
                }
                seleccion.CompletarVuelos(vuelos);

                ViewData["Title"] = "Datos de los pasajeros";
                ViewData["Seleccion"] = seleccion;
                ViewBag.TiposDocumento = new SelectList(await _context.ObtenerCatalogoAsync("TipoDocumentoIdentidad"), "codigo", "descripcion");
                return View(pasajeros);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al cargar el paso de pasajeros.");
                TempData["Error"] = "No se pudo cargar el formulario de pasajeros. Intente de nuevo.";
                return RedirectToAction("Index", "Busqueda");
            }
        }

        // POST: MiReserva/Pasajeros  (cada Pasajero se valida con Partial_Pasajero: Data Annotations + IValidatableObject)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Pasajeros(List<Pasajero> pasajeros, string? accion)
        {
            try
            {
                var seleccion = _viaje.LeerSeleccion();
                if (seleccion == null)
                {
                    return RedirectToAction("Index", "Busqueda");
                }
                if (pasajeros.Count != seleccion.CantidadPasajeros)
                {
                    return RedirectToAction(nameof(Pasajeros));
                }

                var tiposValidos = await _context.ObtenerCatalogoAsync("TipoDocumentoIdentidad");
                for (var i = 0; i < pasajeros.Count; i++)
                {
                    var tipo = tiposValidos.FirstOrDefault(t => t.codigo == pasajeros[i].tipoDocumento.codigo);
                    if (tipo == null)
                    {
                        ModelState.AddModelError($"[{i}].tipoDocumento.codigo", "Seleccione el tipo de documento.");
                    }
                    else
                    {
                        pasajeros[i].tipoDocumento.descripcion = tipo.descripcion;
                    }
                    // Quita espacios y deja el documento en mayusculas (solo si los campos llegaron)
                    if (pasajeros[i].numeroDocumento != null && pasajeros[i].nombres != null && pasajeros[i].apellidos != null)
                    {
                        pasajeros[i].Normalizar();
                    }
                }
                // No repetir el mismo documento en la misma reserva
                foreach (var i in Pasajero.DocumentosRepetidos(pasajeros))
                {
                    ModelState.AddModelError($"[{i}].numeroDocumento", "Este documento ya está en otro pasajero de la reserva.");
                }

                // «Regresar a asientos» conserva lo escrito aunque tenga errores
                _viaje.GuardarPasajeros(pasajeros);
                if (accion == "regresar")
                {
                    return RedirectToAction(nameof(SeleccionAsiento));
                }

                if (!ModelState.IsValid)
                {
                    var vuelos = await _viaje.CargarVuelosAsync(seleccion.VuelosIds);
                    seleccion.CompletarVuelos(vuelos);
                    ViewData["Title"] = "Datos de los pasajeros";
                    ViewData["Seleccion"] = seleccion;
                    ViewBag.TiposDocumento = new SelectList(tiposValidos, "codigo", "descripcion");
                    return View(pasajeros);
                }
                return RedirectToAction(nameof(Confirmar));
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al guardar los pasajeros.");
                TempData["Error"] = "No se pudieron guardar los datos de los pasajeros. Intente de nuevo.";
                return RedirectToAction(nameof(Pasajeros));
            }
        }

        // ======================= CONFIRMAR LA RESERVA (paso 3) =======================

        // GET: MiReserva/Confirmar
        public async Task<IActionResult> Confirmar()
        {
            try
            {
                var seleccion = _viaje.LeerSeleccion();
                var pasajeros = _viaje.LeerPasajeros();
                if (seleccion == null || pasajeros.Count == 0)
                {
                    TempData["Error"] = "No hay una selección en curso. Busque un vuelo.";
                    return RedirectToAction("Index", "Busqueda");
                }
                var vuelos = await _viaje.CargarVuelosAsync(seleccion.VuelosIds);
                if (vuelos.Count == 0)
                {
                    return RedirectToAction("Index", "Busqueda");
                }
                seleccion.CompletarVuelos(vuelos);
                seleccion.CompletarPasajeros(pasajeros);

                ViewData["Title"] = "Confirmar reserva";
                return View(seleccion);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al cargar la confirmacion de la reserva.");
                TempData["Error"] = "No se pudo cargar el resumen de la reserva. Intente de nuevo.";
                return RedirectToAction("Index", "Busqueda");
            }
        }

        // POST: MiReserva/Confirmar   accion = "reservar" o "pagar"
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Confirmar(bool aceptaCondiciones, string? accion)
        {
            try
            {
                var seleccion = _viaje.LeerSeleccion();
                var pasajeros = _viaje.LeerPasajeros();
                if (seleccion == null || pasajeros.Count == 0)
                {
                    // Doble envio: la reserva ya se registro y la seleccion se limpio
                    return RedirectToAction(nameof(Index));
                }
                if (!aceptaCondiciones)
                {
                    ModelState.AddModelError("aceptaCondiciones", "Debe aceptar las condiciones de la reserva.");
                    var vuelos = await _viaje.CargarVuelosAsync(seleccion.VuelosIds);
                    seleccion.CompletarVuelos(vuelos);
                    seleccion.CompletarPasajeros(pasajeros);
                    ViewData["Title"] = "Confirmar reserva";
                    return View(seleccion);
                }

                var (reserva, errores) = await _viaje.RegistrarReservaAsync(_userManager.GetUserId(User)!, seleccion, pasajeros);
                if (reserva == null)
                {
                    // Si la revalidacion falla se vuelve al plano indicando el problema
                    TempData["Error"] = string.Join(" ", errores);
                    return errores.Any(e => e.Contains("asiento", StringComparison.OrdinalIgnoreCase) && !e.Contains("ya tiene un asiento"))
                        ? RedirectToAction(nameof(SeleccionAsiento))
                        : RedirectToAction(nameof(Pasajeros));
                }

                _viaje.LimpiarSeleccion();
                TempData["Mensaje"] = "Reserva " + reserva.codigoReserva + " registrada. Estado: Pendiente de pago.";
                return accion == "pagar"
                    ? RedirectToAction(nameof(Pagar), new { id = reserva._id })
                    : RedirectToAction(nameof(Confirmacion), new { id = reserva._id });
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al registrar la reserva.");
                TempData["Error"] = "No se pudo registrar la reserva. Intente de nuevo.";
                return RedirectToAction(nameof(Confirmar));
            }
        }

        // ======================= PAGO SIMULADO (paso 4) =======================

        // GET: MiReserva/Pagar/5
        public async Task<IActionResult> Pagar(string id)
        {
            try
            {
                var reserva = await _viaje.ReservaDelUsuarioAsync(id, _userManager.GetUserId(User)!);
                if (reserva == null)
                {
                    return NotFound();
                }
                if (reserva.estado != "PENDIENTE")
                {
                    TempData["Error"] = "La reserva " + reserva.codigoReserva + " está " + reserva.estado.ToLower() + ": no se puede pagar.";
                    return RedirectToAction(nameof(Index));
                }
                reserva.CompraDatos = await _viaje.ObtenerOCrearCompraAsync(reserva);

                ViewData["Title"] = "Pago";
                ViewData["Metodos"] = await _context.Catalogos.Find(c => c.tipo == "MetodoPago" && c.activo != false).SortBy(c => c.codigo).ToListAsync();
                ViewData["Marcas"] = await _context.Catalogos.Find(c => c.tipo == "MarcaTarjeta" && c.activa != false).SortBy(c => c.descripcion).ToListAsync();
                ViewData["MetodoElegido"] = "TARJETA_CREDITO";
                ViewData["MarcaElegida"] = null;
                return View(reserva);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al preparar el pago.");
                TempData["Error"] = "No se pudo preparar el pago. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: MiReserva/Pagar/5  (el numero, el vencimiento y el codigo NO se guardan)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Pagar(string id, [Bind("metodoPago,marcaTarjeta,nombreTitular")] PagoCompra pago,
                                               string? numeroTarjeta, string? vencimiento, string? codigoSeguridad)
        {
            try
            {
                var reserva = await _viaje.ReservaDelUsuarioAsync(id, _userManager.GetUserId(User)!);
                if (reserva == null)
                {
                    return NotFound();
                }
                if (reserva.estado != "PENDIENTE")
                {
                    TempData["Error"] = "La reserva " + reserva.codigoReserva + " ya no está pendiente de pago.";
                    return RedirectToAction(nameof(Confirmacion), new { id });
                }
                var compra = await _viaje.ObtenerOCrearCompraAsync(reserva);
                reserva.CompraDatos = compra;

                // ---------- Validaciones del servidor ----------
                if (!await _context.Catalogos.Find(c => c.tipo == "MetodoPago" && c.codigo == pago.metodoPago && c.activo != false).AnyAsync())
                {
                    ModelState.AddModelError("metodoPago", "Seleccione el método de pago.");
                }
                var marca = await _context.Catalogos.Find(c => c.tipo == "MarcaTarjeta" && c.codigo == pago.marcaTarjeta && c.activa != false).FirstOrDefaultAsync();
                if (marca == null)
                {
                    ModelState.AddModelError("marcaTarjeta", "Seleccione la marca de la tarjeta.");
                }
                else
                {
                    var error = Compra.ValidarTarjeta(marca, numeroTarjeta, codigoSeguridad);
                    if (error != null) ModelState.AddModelError(error.StartsWith("El código") ? "codigoSeguridad" : "numeroTarjeta", error);
                }
                var errorTitular = Compra.ValidarTitular(pago.nombreTitular);
                if (errorTitular != null) ModelState.AddModelError("nombreTitular", errorTitular);
                var errorVencimiento = Compra.ValidarVencimiento(vencimiento, DateTime.Today);
                if (errorVencimiento != null) ModelState.AddModelError("vencimiento", errorVencimiento);

                if (!ModelState.IsValid)
                {
                    // Por seguridad, el numero y el codigo se vacian al volver con errores
                    ViewData["Title"] = "Pago";
                    ViewData["Metodos"] = await _context.Catalogos.Find(c => c.tipo == "MetodoPago" && c.activo != false).SortBy(c => c.codigo).ToListAsync();
                    ViewData["Marcas"] = await _context.Catalogos.Find(c => c.tipo == "MarcaTarjeta" && c.activa != false).SortBy(c => c.descripcion).ToListAsync();
                    ViewData["MetodoElegido"] = pago.metodoPago ?? "TARJETA_CREDITO";
                    ViewData["MarcaElegida"] = pago.marcaTarjeta;
                    ViewData["NombreTitular"] = pago.nombreTitular;
                    ViewData["Vencimiento"] = vencimiento;
                    return View(reserva);
                }

                var resultado = await _viaje.RegistrarPagoAsync(compra, reserva, pago, numeroTarjeta!);
                TempData[resultado == "APROBADO" ? "Mensaje" : "Error"] = resultado switch
                {
                    "APROBADO" => "Pago simulado aprobado. La reserva " + reserva.codigoReserva + " quedó confirmada.",
                    "RECHAZADO" => "Pago simulado rechazado. Puede intentar con otra tarjeta.",
                    _ => "Esta compra ya fue pagada."
                };
                return RedirectToAction(nameof(Confirmacion), new { id });
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al registrar el pago simulado.");
                TempData["Error"] = "No se pudo registrar el pago. Intente de nuevo.";
                return RedirectToAction(nameof(Pagar), new { id });
            }
        }

        // ======================= CONFIRMACION =======================

        // GET: MiReserva/Confirmacion/5
        public async Task<IActionResult> Confirmacion(string id)
        {
            try
            {
                var reserva = await _viaje.ReservaDelUsuarioAsync(id, _userManager.GetUserId(User)!);
                if (reserva == null)
                {
                    // Identificador ajeno o inexistente: no se revela nada
                    return NotFound();
                }
                ViewData["Title"] = "Confirmación";
                return View(reserva);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al consultar la confirmacion.");
                TempData["Error"] = "No se pudo consultar la reserva. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // ======================= GESTION Y CANCELACION =======================

        // GET: MiReserva/Gestionar/5
        public async Task<IActionResult> Gestionar(string id)
        {
            try
            {
                var reserva = await _viaje.ReservaDelUsuarioAsync(id, _userManager.GetUserId(User)!);
                if (reserva == null)
                {
                    return NotFound();
                }
                ViewData["Title"] = "Reserva " + reserva.codigoReserva;
                ViewData["MotivoNoCancelar"] = reserva.MotivoNoCancelar(reserva.VuelosReserva, AerolineaMongoContext.Ahora());
                return View(reserva);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al consultar la reserva.");
                TempData["Error"] = "No se pudo consultar la reserva. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: MiReserva/Cancelar/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancelar(string id, string? motivoCancelacion)
        {
            try
            {
                var reserva = await _viaje.ReservaDelUsuarioAsync(id, _userManager.GetUserId(User)!);
                if (reserva == null)
                {
                    return NotFound();
                }
                var motivo = reserva.MotivoNoCancelar(reserva.VuelosReserva, AerolineaMongoContext.Ahora());
                var texto = motivoCancelacion?.Trim() ?? "";
                if (motivo != null)
                {
                    TempData["Error"] = "No se puede cancelar: " + motivo;
                }
                // En una reserva pagada el motivo es obligatorio (10 a 300 caracteres)
                else if (reserva.estado == "CONFIRMADA" && (texto.Length < 10 || texto.Length > 300))
                {
                    TempData["Error"] = "Escriba el motivo de la cancelación (10 a 300 caracteres).";
                }
                else if (!await _viaje.CancelarAsync(reserva, texto))
                {
                    TempData["Error"] = "El estado de la reserva cambió. Revise el detalle actualizado.";
                }
                else
                {
                    TempData["Mensaje"] = "Reserva " + reserva.codigoReserva + " cancelada." +
                        (reserva.CompraDatos?.estado == "PAGADA" ? " Se registró el reverso simulado del pago y la nota de crédito académica." : "");
                }
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al cancelar la reserva.");
                TempData["Error"] = "No se pudo cancelar la reserva. Intente de nuevo.";
            }
            return RedirectToAction(nameof(Gestionar), new { id });
        }
    }
}
