using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using MongoDB.Bson;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Utilitarios.Filters;
using MoldeMVC_Core.Utilitarios.Services;
using MoldeMVC_Core.Models;

namespace MoldeMVC_Core.Controllers
{
    // Compras con sus pagos simulados y comprobantes embebidos
    [Authorize]
    public class CompraController : Controller
    {
        // Contexto de MongoDB (Scoped): un IMongoCollection por coleccion; usa el MongoClient Singleton
        private readonly AerolineaMongoContext _context;
        private readonly ServicioPermisos _permisos;
        private readonly ILogger<CompraController> _logger;

        public CompraController(AerolineaMongoContext context, ServicioPermisos permisos, ILogger<CompraController> logger)
        {
            _context = context;
            _permisos = permisos;
            _logger = logger;
        }

        // ======================= LISTAR Y DETALLE =======================

        // GET: Compra
        [AutorizarPermiso(ModulosSistema.Compras, AccionesPermiso.Ver)]
        public async Task<IActionResult> Index()
        {
            try
            {
                var compras = await _context.Compras
                    .Find(Builders<Compra>.Filter.Empty)
                    .SortByDescending(c => c.fechaCompra)
                    .ToListAsync();
                var reservas = await _context.Reservas
                    .Find(Builders<Reserva>.Filter.In(r => r._id, compras.Select(c => c.reservaId)))
                    .ToListAsync();
                foreach (var c in compras)
                {
                    c.Reserva = reservas.FirstOrDefault(r => r._id == c.reservaId);
                }

                ViewData["PuedeCrear"] = await _permisos.TienePermisoAsync(User, ModulosSistema.Compras, AccionesPermiso.Crear);
                ViewData["PuedeActualizar"] = await _permisos.TienePermisoAsync(User, ModulosSistema.Compras, AccionesPermiso.Actualizar);
                ViewData["PuedeEliminar"] = await _permisos.TienePermisoAsync(User, ModulosSistema.Compras, AccionesPermiso.Eliminar);
                return View(compras);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al listar las compras.");
                TempData["Error"] = "No se pudieron consultar las compras. Intente de nuevo.";
                return RedirectToAction("Index", "Home");
            }
        }

        // GET: Compra/Details/5  (pagos y comprobantes)
        [AutorizarPermiso(ModulosSistema.Compras, AccionesPermiso.Ver)]
        public async Task<IActionResult> Details(string id)
        {
            try
            {
                var compra = await _context.Compras
                    .Find(AerolineaMongoContext.FiltroId<Compra>(id))
                    .FirstOrDefaultAsync();
                if (compra == null)
                {
                    return NotFound();
                }
                compra.Reserva = await _context.Reservas.Find(AerolineaMongoContext.FiltroId<Reserva>(compra.reservaId)).FirstOrDefaultAsync();

                ViewData["PuedeActualizar"] = await _permisos.TienePermisoAsync(User, ModulosSistema.Compras, AccionesPermiso.Actualizar);
                return View(compra);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al consultar la compra.");
                TempData["Error"] = "No se pudo consultar la compra. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // ======================= CREAR =======================

        // GET: Compra/Create?reservaId=...
        [AutorizarPermiso(ModulosSistema.Compras, AccionesPermiso.Crear)]
        public async Task<IActionResult> Create(string? reservaId)
        {
            try
            {
                var compra = new Compra { reservaId = reservaId ?? "", estado = "PENDIENTE" };

                // Reservas pendientes que aun no tienen compra
                var conCompra = (await _context.Compras.Find(Builders<Compra>.Filter.Empty).ToListAsync()).Select(c => c.reservaId).ToHashSet();
                var pendientes = await _context.Reservas.Find(r => r.estado == "PENDIENTE").SortByDescending(r => r.idSql).ToListAsync();
                ViewData["Reservas"] = new SelectList(pendientes.Where(r => !conCompra.Contains(r._id) || r._id == compra.reservaId), "_id", "Texto", compra.reservaId);
                if (ObjectId.TryParse(compra.reservaId, out _))
                {
                    var asignaciones = await _context.ObtenerAsignacionesQueOcupanAsync(Builders<Asignacion>.Filter.Eq(a => a.reservaId, compra.reservaId));
                    ViewData["Total"] = Catalogo.Dinero(Compra.TotalReserva(asignaciones));
                }
                ViewData["Estados"] = new SelectList(await _context.ObtenerCatalogoAsync("EstadoCompra"), "codigo", "descripcion", compra.estado);
                return View(compra);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al preparar el formulario de compra.");
                TempData["Error"] = "No se pudo abrir el formulario. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Compra/Create
        [AutorizarPermiso(ModulosSistema.Compras, AccionesPermiso.Crear)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("reservaId,estado")] Compra compra)
        {
            try
            {
                compra.estado = "PENDIENTE";
                if (ModelState.IsValid)
                {
                    var reserva = await _context.Reservas
                        .Find(AerolineaMongoContext.FiltroId<Reserva>(compra.reservaId))
                        .FirstOrDefaultAsync();
                    if (reserva == null || reserva.estado != "PENDIENTE")
                    {
                        ModelState.AddModelError("reservaId", "Solo se compra una reserva pendiente de pago.");
                    }
                    else if (await _context.Compras.Find(c => c.reservaId == compra.reservaId).AnyAsync())
                    {
                        ModelState.AddModelError("reservaId", "Esa reserva ya tiene una compra registrada.");
                    }
                    else
                    {
                        // Importe = suma de los asientos que ocupa la reserva (logica en Compra_Calculos)
                        var asignaciones = await _context.ObtenerAsignacionesQueOcupanAsync(Builders<Asignacion>.Filter.Eq(a => a.reservaId, compra.reservaId));
                        compra.importe = Compra.TotalReserva(asignaciones);
                        if (compra.importe == 0)
                        {
                            ModelState.AddModelError("reservaId", "La reserva no tiene asientos.");
                        }
                    }
                }

                if (ModelState.IsValid)
                {
                    try
                    {
                        compra._id = ObjectId.GenerateNewId().ToString();
                        compra.idSql = await _context.SiguienteIdSqlAsync(_context.Compras);
                        compra.fechaCompra = AerolineaMongoContext.Ahora();
                        compra.moneda = (await _context.ObtenerCatalogoAsync("Moneda")).FirstOrDefault()?.codigo ?? "USD";
                        // Clave unica de la operacion
                        compra.claveIdempotencia = Guid.NewGuid().ToString();
                        await _context.Compras.InsertOneAsync(compra);
                        return RedirectToAction(nameof(Pagar), new { id = compra._id });
                    }
                    catch (MongoWriteException ex)
                    {
                        ModelState.AddModelError("", AerolineaMongoContext.MensajeError(ex));
                    }
                }

                var conCompra = (await _context.Compras.Find(Builders<Compra>.Filter.Empty).ToListAsync()).Select(c => c.reservaId).ToHashSet();
                var pendientes = await _context.Reservas.Find(r => r.estado == "PENDIENTE").SortByDescending(r => r.idSql).ToListAsync();
                ViewData["Reservas"] = new SelectList(pendientes.Where(r => !conCompra.Contains(r._id) || r._id == compra.reservaId), "_id", "Texto", compra.reservaId);
                if (ObjectId.TryParse(compra.reservaId, out _))
                {
                    var asignaciones = await _context.ObtenerAsignacionesQueOcupanAsync(Builders<Asignacion>.Filter.Eq(a => a.reservaId, compra.reservaId));
                    ViewData["Total"] = Catalogo.Dinero(Compra.TotalReserva(asignaciones));
                }
                ViewData["Estados"] = new SelectList(await _context.ObtenerCatalogoAsync("EstadoCompra"), "codigo", "descripcion", compra.estado);
                return View(compra);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al registrar la compra.");
                TempData["Error"] = "No se pudo registrar la compra. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // ======================= EDITAR =======================

        // GET: Compra/Edit/5  (solo el estado: anular)
        [AutorizarPermiso(ModulosSistema.Compras, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> Edit(string id)
        {
            try
            {
                var compra = await _context.Compras
                    .Find(AerolineaMongoContext.FiltroId<Compra>(id))
                    .FirstOrDefaultAsync();
                if (compra == null)
                {
                    return NotFound();
                }
                compra.Reserva = await _context.Reservas.Find(AerolineaMongoContext.FiltroId<Reserva>(compra.reservaId)).FirstOrDefaultAsync();
                ViewData["Estados"] = new SelectList(Compra.EstadosElegibles(await _context.ObtenerCatalogoAsync("EstadoCompra"), compra.estado), "codigo", "descripcion", compra.estado);
                return View(compra);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al abrir la compra para editar.");
                TempData["Error"] = "No se pudo abrir la compra. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Compra/Edit/5
        [AutorizarPermiso(ModulosSistema.Compras, AccionesPermiso.Actualizar)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, [Bind("_id,reservaId,estado")] Compra compra)
        {
            try
            {
                var original = await _context.Compras
                    .Find(AerolineaMongoContext.FiltroId<Compra>(id))
                    .FirstOrDefaultAsync();
                if (id != compra._id || original == null)
                {
                    return NotFound();
                }

                if (!Compra.EstadosPermitidos(original.estado).Contains(compra.estado))
                {
                    ModelState.AddModelError("estado", "No se puede pasar de " + original.estado + " a " + compra.estado + ".");
                }
                // PAGADA solo con un pago aprobado
                if (compra.estado == "PAGADA" && original.estado != "PAGADA" && !original.TienePagoAprobado)
                {
                    ModelState.AddModelError("estado", "La compra solo queda pagada con un pago aprobado.");
                }
                if (!ModelState.IsValid)
                {
                    original.Reserva = await _context.Reservas.Find(AerolineaMongoContext.FiltroId<Reserva>(original.reservaId)).FirstOrDefaultAsync();
                    original.estado = compra.estado;
                    ViewData["Estados"] = new SelectList(Compra.EstadosElegibles(await _context.ObtenerCatalogoAsync("EstadoCompra"), original.estado), "codigo", "descripcion", original.estado);
                    return View(original);
                }

                await _context.Compras.UpdateManyAsync(Builders<Compra>.Filter.Eq(c => c._id, id), Builders<Compra>.Update.Set(c => c.estado, compra.estado));
                // Al anular, el pago aprobado queda reversado
                if (compra.estado == "ANULADA")
                {
                    await _context.Compras.UpdateManyAsync(Builders<Compra>.Filter.Eq(c => c._id, id), Builders<Compra>.Update.Set("pagos.$[p].estado", "REVERSADO"),
                        new UpdateOptions { ArrayFilters = new[] { new BsonDocumentArrayFilterDefinition<BsonDocument>(new BsonDocument("p.estado", "APROBADO")) } });
                }
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al cambiar el estado de la compra.");
                TempData["Error"] = "No se pudo guardar el cambio. Intente de nuevo.";
            }
            return RedirectToAction(nameof(Details), new { id });
        }

        // ======================= ELIMINAR =======================

        // GET: Compra/Delete/5
        [AutorizarPermiso(ModulosSistema.Compras, AccionesPermiso.Eliminar)]
        public async Task<IActionResult> Delete(string id)
        {
            try
            {
                var compra = await _context.Compras
                    .Find(AerolineaMongoContext.FiltroId<Compra>(id))
                    .FirstOrDefaultAsync();
                if (compra == null)
                {
                    return NotFound();
                }
                compra.Reserva = await _context.Reservas.Find(AerolineaMongoContext.FiltroId<Reserva>(compra.reservaId)).FirstOrDefaultAsync();
                return View(compra);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al abrir la compra para eliminar.");
                TempData["Error"] = "No se pudo abrir la compra. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Compra/Delete/5
        [AutorizarPermiso(ModulosSistema.Compras, AccionesPermiso.Eliminar)]
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            try
            {
                var compra = await _context.Compras
                    .Find(AerolineaMongoContext.FiltroId<Compra>(id))
                    .FirstOrDefaultAsync();
                if (compra == null)
                {
                    return NotFound();
                }
                if (compra.pagos.Count + compra.comprobantes.Count > 0)
                {
                    compra.Reserva = await _context.Reservas.Find(AerolineaMongoContext.FiltroId<Reserva>(compra.reservaId)).FirstOrDefaultAsync();
                    ModelState.AddModelError("", "No se puede eliminar: la compra tiene pagos o comprobantes. Puede anularla.");
                    return View("Delete", compra);
                }
                await _context.Compras.DeleteOneAsync(AerolineaMongoContext.FiltroId<Compra>(id));
                return RedirectToAction(nameof(Index));
            }
            catch (MongoException ex)
            {
                // Mensaje sin detalles tecnicos
                _logger.LogError(ex, "Error al eliminar la compra.");
                TempData["Error"] = "No se pudo eliminar el registro. Intente de nuevo.";
                return RedirectToAction(nameof(Delete), new { id });
            }
        }

        // ======================= PAGO Y COMPROBANTES =======================

        // GET: Compra/Pagar/5  (pago simulado)
        [AutorizarPermiso(ModulosSistema.Compras, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> Pagar(string id)
        {
            try
            {
                var compra = await _context.Compras
                    .Find(AerolineaMongoContext.FiltroId<Compra>(id))
                    .FirstOrDefaultAsync();
                if (compra == null)
                {
                    return NotFound();
                }
                compra.Reserva = await _context.Reservas.Find(AerolineaMongoContext.FiltroId<Reserva>(compra.reservaId)).FirstOrDefaultAsync();
                var marcas = (await _context.ObtenerCatalogoAsync("MarcaTarjeta")).Where(c => c.activa != false).ToList();

                ViewData["Compra"] = compra;
                ViewData["Metodos"] = new SelectList((await _context.ObtenerCatalogoAsync("MetodoPago")).Where(c => c.activo != false), "codigo", "descripcion");
                ViewData["Marcas"] = new SelectList(marcas, "codigo", "descripcion");
                ViewData["ReglasMarcas"] = marcas;
                return View(new PagoCompra { nombreTitular = "TITULAR FICTICIO" });
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al preparar el pago de la compra.");
                TempData["Error"] = "No se pudo preparar el pago. Intente de nuevo.";
                return RedirectToAction(nameof(Details), new { id });
            }
        }

        // POST: Compra/Pagar/5  (el numero y el codigo de la tarjeta no se guardan: solo los 4 ultimos digitos)
        [AutorizarPermiso(ModulosSistema.Compras, AccionesPermiso.Actualizar)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Pagar(string id, [Bind("estado,metodoPago,marcaTarjeta,nombreTitular")] PagoCompra pago, string? numeroTarjeta, string? codigoSeguridad)
        {
            try
            {
                var compra = await _context.Compras
                    .Find(AerolineaMongoContext.FiltroId<Compra>(id))
                    .FirstOrDefaultAsync();
                if (compra == null)
                {
                    return NotFound();
                }

                if (compra.estado != "PENDIENTE" || compra.TienePagoAprobado)
                {
                    ModelState.AddModelError("", "Esta compra ya no admite pagos (" + compra.estado + ").");
                }
                if (!await _context.Catalogos.Find(c => c.tipo == "MetodoPago" && c.codigo == pago.metodoPago && c.activo != false).AnyAsync())
                {
                    ModelState.AddModelError("metodoPago", "Seleccione un método de pago válido.");
                }
                var marca = await _context.Catalogos
                    .Find(c => c.tipo == "MarcaTarjeta" && c.codigo == pago.marcaTarjeta && c.activa != false)
                    .FirstOrDefaultAsync();
                if (marca == null)
                {
                    ModelState.AddModelError("marcaTarjeta", "Seleccione una marca válida.");
                }
                else
                {
                    // Validacion de la tarjeta con el catalogo MarcaTarjeta (logica en Compra_Calculos)
                    var error = Compra.ValidarTarjeta(marca, numeroTarjeta, codigoSeguridad);
                    if (error != null)
                    {
                        ModelState.AddModelError("numeroTarjeta", error);
                    }
                }
                if (!ModelState.IsValid)
                {
                    compra.Reserva = await _context.Reservas.Find(AerolineaMongoContext.FiltroId<Reserva>(compra.reservaId)).FirstOrDefaultAsync();
                    var marcas = (await _context.ObtenerCatalogoAsync("MarcaTarjeta")).Where(c => c.activa != false).ToList();
                    ViewData["Compra"] = compra;
                    ViewData["Metodos"] = new SelectList((await _context.ObtenerCatalogoAsync("MetodoPago")).Where(c => c.activo != false), "codigo", "descripcion");
                    ViewData["Marcas"] = new SelectList(marcas, "codigo", "descripcion");
                    ViewData["ReglasMarcas"] = marcas;
                    return View(pago);
                }

                var reserva = await _context.Reservas
                    .Find(AerolineaMongoContext.FiltroId<Reserva>(compra.reservaId))
                    .FirstOrDefaultAsync();
                pago.idSql = await _context.SiguienteIdSqlAsync(_context.Compras, "pagos");
                pago.fechaPago = AerolineaMongoContext.Ahora();
                compra.PrepararPago(pago, numeroTarjeta!, reserva?.codigoReserva);

                // El filtro exige que la compra siga PENDIENTE y sin pago aprobado (un doble clic no cobra dos veces)
                var filtro = Builders<Compra>.Filter.Eq(c => c._id, compra._id)
                    & Builders<Compra>.Filter.Eq(c => c.estado, "PENDIENTE")
                    & Builders<Compra>.Filter.Not(Builders<Compra>.Filter.ElemMatch(c => c.pagos, p => p.estado == "APROBADO"));
                var cambios = Builders<Compra>.Update.Push(c => c.pagos, pago);
                if (pago.estado == "APROBADO")
                {
                    cambios = cambios.Set(c => c.estado, "PAGADA");
                }
                if ((await _context.Compras.UpdateManyAsync(filtro, cambios)).ModifiedCount == 0)
                {
                    TempData["Error"] = "Esta compra ya fue pagada.";
                    return RedirectToAction(nameof(Details), new { id });
                }

                if (pago.estado == "APROBADO")
                {
                    // Con el pago aprobado la reserva queda CONFIRMADA y sus asientos ocupados
                    await _context.Reservas.UpdateManyAsync(Builders<Reserva>.Filter.Eq(r => r._id, compra.reservaId) & Builders<Reserva>.Filter.Eq(r => r.estado, "PENDIENTE"),
                        Builders<Reserva>.Update.Set(r => r.estado, "CONFIRMADA").Set(r => r.fechaExpiracion, null));
                    await _context.Asignaciones.UpdateManyAsync(Builders<Asignacion>.Filter.Eq(a => a.reservaId, compra.reservaId) & Builders<Asignacion>.Filter.Eq(a => a.estado, "PENDIENTE"),
                        Builders<Asignacion>.Update.Set(a => a.estado, "CONFIRMADA"));
                    TempData["Mensaje"] = "Pago aprobado. La compra quedó pagada y la reserva confirmada.";
                }
                else
                {
                    TempData["Mensaje"] = "Pago rechazado. Puede intentar de nuevo.";
                }
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al registrar el pago de la compra.");
                TempData["Error"] = "No se pudo guardar el cambio. Intente de nuevo.";
            }
            return RedirectToAction(nameof(Details), new { id });
        }

        // GET: Compra/EmitirComprobante/5
        [AutorizarPermiso(ModulosSistema.Compras, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> EmitirComprobante(string id)
        {
            try
            {
                var compra = await _context.Compras
                    .Find(AerolineaMongoContext.FiltroId<Compra>(id))
                    .FirstOrDefaultAsync();
                if (compra == null)
                {
                    return NotFound();
                }
                compra.Reserva = await _context.Reservas.Find(AerolineaMongoContext.FiltroId<Reserva>(compra.reservaId)).FirstOrDefaultAsync();
                var comprobante = new ComprobanteCompra { tipo = compra.TipoComprobanteSugerido };
                ViewData["Compra"] = compra;
                ViewData["Tipos"] = new SelectList(await _context.ObtenerCatalogoAsync("TipoComprobante"), "codigo", "descripcion", comprobante.tipo);
                return View(comprobante);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al preparar la emision del comprobante.");
                TempData["Error"] = "No se pudo abrir el formulario. Intente de nuevo.";
                return RedirectToAction(nameof(Details), new { id });
            }
        }

        // POST: Compra/EmitirComprobante/5
        [AutorizarPermiso(ModulosSistema.Compras, AccionesPermiso.Actualizar)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EmitirComprobante(string id, [Bind("tipo")] ComprobanteCompra comprobante)
        {
            try
            {
                var compra = await _context.Compras
                    .Find(AerolineaMongoContext.FiltroId<Compra>(id))
                    .FirstOrDefaultAsync();
                if (compra == null)
                {
                    return NotFound();
                }

                if (!await _context.Catalogos.Find(c => c.tipo == "TipoComprobante" && c.codigo == comprobante.tipo).AnyAsync())
                {
                    ModelState.AddModelError("tipo", "Seleccione un tipo válido.");
                }
                else
                {
                    // Logica en Compra_Calculos
                    var motivo = compra.MotivoNoEmitir(comprobante.tipo);
                    if (motivo != null)
                    {
                        ModelState.AddModelError("tipo", motivo);
                    }
                }
                if (!ModelState.IsValid)
                {
                    compra.Reserva = await _context.Reservas.Find(AerolineaMongoContext.FiltroId<Reserva>(compra.reservaId)).FirstOrDefaultAsync();
                    ViewData["Compra"] = compra;
                    ViewData["Tipos"] = new SelectList(await _context.ObtenerCatalogoAsync("TipoComprobante"), "codigo", "descripcion", comprobante.tipo);
                    return View(comprobante);
                }

                comprobante.idSql = await _context.SiguienteIdSqlAsync(_context.Compras, "comprobantes");
                comprobante.numero = Compra.SiguienteNumero(await _context.Compras.Find(Builders<Compra>.Filter.Empty).ToListAsync(), comprobante.tipo);
                comprobante.fechaEmision = AerolineaMongoContext.Ahora();
                comprobante.estado = "EMITIDO";
                await _context.Compras.UpdateManyAsync(Builders<Compra>.Filter.Eq(c => c._id, id), Builders<Compra>.Update.Push(c => c.comprobantes, comprobante));
                return RedirectToAction(nameof(Comprobante), new { id, numero = comprobante.numero });
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al emitir el comprobante.");
                TempData["Error"] = "No se pudo emitir el comprobante. Intente de nuevo.";
                return RedirectToAction(nameof(Details), new { id });
            }
        }

        // GET: Compra/Comprobante/5?numero=CNF-000001  (visualizar e imprimir)
        [AutorizarPermiso(ModulosSistema.Compras, AccionesPermiso.Ver)]
        public async Task<IActionResult> Comprobante(string id, string numero)
        {
            try
            {
                var compra = await _context.Compras
                    .Find(AerolineaMongoContext.FiltroId<Compra>(id))
                    .FirstOrDefaultAsync();
                if (compra == null || compra.Comprobante(numero) == null)
                {
                    return NotFound();
                }
                compra.Reserva = await _context.Reservas.Find(AerolineaMongoContext.FiltroId<Reserva>(compra.reservaId)).FirstOrDefaultAsync();
                ViewData["Comprobante"] = compra.Comprobante(numero);
                ViewData["Emisor"] = await _context.DatosEmisor
                    .Find(Builders<DatosEmisor>.Filter.Empty)
                    .FirstOrDefaultAsync();
                return View(compra);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al consultar el comprobante.");
                TempData["Error"] = "No se pudo consultar el comprobante. Intente de nuevo.";
                return RedirectToAction(nameof(Details), new { id });
            }
        }

        // POST: Compra/AnularComprobante/5?numero=...
        [AutorizarPermiso(ModulosSistema.Compras, AccionesPermiso.Actualizar)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AnularComprobante(string id, string numero)
        {
            try
            {
                if (await _context.Compras.Find(AerolineaMongoContext.FiltroId<Compra>(id)).FirstOrDefaultAsync() == null)
                {
                    return NotFound();
                }
                await _context.Compras.UpdateManyAsync(Builders<Compra>.Filter.Eq(c => c._id, id) & Builders<Compra>.Filter.ElemMatch(c => c.comprobantes, c => c.numero == numero),
                    Builders<Compra>.Update.Set("comprobantes.$.estado", "ANULADO"));
                TempData["Mensaje"] = "Comprobante " + numero + " anulado.";
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al anular el comprobante.");
                TempData["Error"] = "No se pudo guardar el cambio. Intente de nuevo.";
            }
            return RedirectToAction(nameof(Details), new { id });
        }
    }
}
