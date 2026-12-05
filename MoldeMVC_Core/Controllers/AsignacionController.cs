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
    // Reserva + pasajero + vuelo + asiento, con el check-in embebido
    [Authorize]
    public class AsignacionController : Controller
    {
        // Contexto de MongoDB (Scoped): un IMongoCollection por coleccion; usa el MongoClient Singleton
        private readonly AerolineaMongoContext _context;
        private readonly ServicioPermisos _permisos;
        private readonly ILogger<AsignacionController> _logger;

        public AsignacionController(AerolineaMongoContext context, ServicioPermisos permisos, ILogger<AsignacionController> logger)
        {
            _context = context;
            _permisos = permisos;
            _logger = logger;
        }

        // ======================= LISTAR Y DETALLE =======================

        // GET: Asignacion
        [AutorizarPermiso(ModulosSistema.Asignaciones, AccionesPermiso.Ver)]
        public async Task<IActionResult> Index()
        {
            try
            {
                var asignaciones = await _context.Asignaciones
                    .Find(Builders<Asignacion>.Filter.Empty)
                    .SortByDescending(a => a.fechaAsignacion)
                    .ToListAsync();
                var reservas = await _context.Reservas
                    .Find(Builders<Reserva>.Filter.In(r => r._id, asignaciones.Select(a => a.reservaId)))
                    .ToListAsync();
                var pasajeros = await _context.Pasajeros
                    .Find(Builders<Pasajero>.Filter.In(p => p._id, asignaciones.Select(a => a.pasajeroId)))
                    .ToListAsync();
                var vuelos = await _context.Vuelos
                    .Find(Builders<Vuelo>.Filter.In(v => v._id, asignaciones.Select(a => a.vueloId)))
                    .ToListAsync();
                Asignacion.CalcularReferencias(asignaciones, reservas, pasajeros, vuelos);

                ViewData["PuedeCrear"] = await _permisos.TienePermisoAsync(User, ModulosSistema.Asignaciones, AccionesPermiso.Crear);
                ViewData["PuedeActualizar"] = await _permisos.TienePermisoAsync(User, ModulosSistema.Asignaciones, AccionesPermiso.Actualizar);
                ViewData["PuedeEliminar"] = await _permisos.TienePermisoAsync(User, ModulosSistema.Asignaciones, AccionesPermiso.Eliminar);
                return View(asignaciones);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al listar las asignaciones.");
                TempData["Error"] = "No se pudieron consultar las asignaciones. Intente de nuevo.";
                return RedirectToAction("Index", "Home");
            }
        }

        // GET: Asignacion/Details/5  (check-in)
        [AutorizarPermiso(ModulosSistema.Asignaciones, AccionesPermiso.Ver)]
        public async Task<IActionResult> Details(string id)
        {
            try
            {
                var asignacion = await _context.Asignaciones
                    .Find(AerolineaMongoContext.FiltroId<Asignacion>(id))
                    .FirstOrDefaultAsync();
                if (asignacion == null)
                {
                    return NotFound();
                }
                asignacion.Reserva = await _context.Reservas.Find(AerolineaMongoContext.FiltroId<Reserva>(asignacion.reservaId)).FirstOrDefaultAsync();
                asignacion.Pasajero = await _context.Pasajeros.Find(AerolineaMongoContext.FiltroId<Pasajero>(asignacion.pasajeroId)).FirstOrDefaultAsync();
                asignacion.Vuelo = await _context.Vuelos.Find(AerolineaMongoContext.FiltroId<Vuelo>(asignacion.vueloId)).FirstOrDefaultAsync();

                ViewData["PuedeActualizar"] = await _permisos.TienePermisoAsync(User, ModulosSistema.Asignaciones, AccionesPermiso.Actualizar);
                return View(asignacion);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al consultar la asignacion.");
                TempData["Error"] = "No se pudo consultar la asignación. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // ======================= CREAR =======================

        // GET: Asignacion/Create?reservaId=...&vueloId=...
        [AutorizarPermiso(ModulosSistema.Asignaciones, AccionesPermiso.Crear)]
        public async Task<IActionResult> Create(string? reservaId, string? vueloId)
        {
            try
            {
                var asignacion = new Asignacion { reservaId = reservaId ?? "", vueloId = vueloId ?? "", estado = "PENDIENTE" };

                // Listas: reservas pendientes y vuelos futuros con aeronave (mas los ya elegidos)
                var reservas = await _context.Reservas
                    .Find(Builders<Reserva>.Filter.Eq(r => r.estado, "PENDIENTE") | Builders<Reserva>.Filter.Eq("_id", Asignacion.ObjectIdSeguro(asignacion.reservaId)))
                    .SortByDescending(r => r.idSql)
                    .ToListAsync();
                var vuelos = await _context.Vuelos
                    .Find((Builders<Vuelo>.Filter.Gte(v => v.fechaOperacion, AerolineaMongoContext.SoloFecha(DateTime.Today)) & Builders<Vuelo>.Filter.Ne(v => v.aeronave, null)
                            & Builders<Vuelo>.Filter.In(v => v.estado, new[] { "PROGRAMADO", "CONFIRMADO" }))
                        | Builders<Vuelo>.Filter.Eq("_id", Asignacion.ObjectIdSeguro(asignacion.vueloId)))
                    .Sort(Builders<Vuelo>.Sort.Ascending(v => v.fechaOperacion).Ascending(v => v.frecuencia.horaSalida))
                    .ToListAsync();
                var pasajeros = await _context.Pasajeros.Find(Builders<Pasajero>.Filter.Empty).SortBy(p => p.apellidos).ToListAsync();

                // Asientos del vuelo elegido marcando los ocupados; la tarifa del vuelo como importe
                var vuelo = vuelos.FirstOrDefault(v => v._id == asignacion.vueloId);
                var aeronave = vuelo?.aeronave == null ? null : await _context.Aeronaves
                    .Find(AerolineaMongoContext.FiltroId<Aeronave>(vuelo.aeronave.aeronaveId))
                    .FirstOrDefaultAsync();
                var ocupados = vuelo == null ? new HashSet<int>()
                    : (await _context.ObtenerAsignacionesQueOcupanAsync(Builders<Asignacion>.Filter.Eq(a => a.vueloId, vuelo._id)))
                        .Select(a => a.numeroAsiento).ToHashSet();
                if (vuelo != null)
                {
                    asignacion.importeTramo = vuelo.Precio;
                }

                ViewData["Reservas"] = new SelectList(reservas, "_id", "Texto", asignacion.reservaId);
                ViewData["Vuelos"] = new SelectList(vuelos, "_id", "Texto", asignacion.vueloId);
                ViewData["Pasajeros"] = new SelectList(pasajeros, "_id", "Texto", asignacion.pasajeroId);
                ViewData["Estados"] = new SelectList(await _context.ObtenerCatalogoAsync("EstadoAsignacion"), "codigo", "descripcion", asignacion.estado);
                ViewData["Asientos"] = Asignacion.OpcionesAsientos(aeronave, ocupados, asignacion.numeroAsiento);
                return View(asignacion);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al preparar el formulario de asignacion.");
                TempData["Error"] = "No se pudo abrir el formulario. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Asignacion/Create
        [AutorizarPermiso(ModulosSistema.Asignaciones, AccionesPermiso.Crear)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("reservaId,vueloId,pasajeroId,numeroAsiento,importeTramo,estado")] Asignacion asignacion)
        {
            try
            {
                asignacion.estado = "PENDIENTE";
                var estadosQueOcupan = await _context.EstadosQueOcupanAsync();
                if (ModelState.IsValid)
                {
                    // ---------- Reglas que necesitan la base (la logica del asiento esta en Asignacion_Calculos) ----------
                    if (!await _context.Catalogos.Find(c => c.tipo == "EstadoAsignacion" && c.codigo == asignacion.estado).AnyAsync())
                    {
                        ModelState.AddModelError("estado", "Seleccione un estado válido.");
                    }
                    var reserva = await _context.Reservas.Find(AerolineaMongoContext.FiltroId<Reserva>(asignacion.reservaId)).FirstOrDefaultAsync();
                    var vuelo = await _context.Vuelos.Find(AerolineaMongoContext.FiltroId<Vuelo>(asignacion.vueloId)).FirstOrDefaultAsync();
                    var pasajero = await _context.Pasajeros.Find(AerolineaMongoContext.FiltroId<Pasajero>(asignacion.pasajeroId)).FirstOrDefaultAsync();
                    if (reserva == null || vuelo == null || pasajero == null)
                    {
                        ModelState.AddModelError("", "Seleccione reserva, vuelo y pasajero válidos.");
                    }
                    else
                    {
                        if (reserva.estado != "PENDIENTE")
                        {
                            ModelState.AddModelError("reservaId", "Solo se agregan asientos a reservas pendientes de pago.");
                        }
                        if (!vuelo.AdmiteReservas(DateTime.Today))
                        {
                            ModelState.AddModelError("vueloId", "Ese vuelo ya no admite reservas.");
                        }
                        // Solo se revisa el cupo si el asiento ocupa inventario (PENDIENTE o CONFIRMADA)
                        if (estadosQueOcupan.Contains(asignacion.estado))
                        {
                            var aeronave = vuelo.aeronave == null ? null : await _context.Aeronaves
                                .Find(AerolineaMongoContext.FiltroId<Aeronave>(vuelo.aeronave.aeronaveId))
                                .FirstOrDefaultAsync();
                            var ocupados = await _context.ObtenerAsignacionesQueOcupanAsync(Builders<Asignacion>.Filter.Eq(a => a.vueloId, vuelo._id));
                            // Asiento existente y libre, vuelo con cupo y pasajero sin repetir (logica en Asignacion_Calculos)
                            foreach (var error in asignacion.ValidarAsiento(vuelo, aeronave, ocupados))
                            {
                                ModelState.AddModelError("", error);
                            }
                            // El titular no tiene otra reserva activa con asientos en el mismo vuelo
                            var otrasReservas = ocupados.Where(a => a.reservaId != reserva._id).Select(a => a.reservaId).Distinct().ToList();
                            if (otrasReservas.Count > 0 && await _context.Reservas.Find(Builders<Reserva>.Filter.In(r => r._id, otrasReservas) &
                                    Builders<Reserva>.Filter.Eq(r => r.usuarioId, reserva.usuarioId) &
                                    Builders<Reserva>.Filter.In(r => r.estado, new[] { "PENDIENTE", "CONFIRMADA" })).AnyAsync())
                            {
                                ModelState.AddModelError("", "El titular ya tiene otra reserva activa en ese vuelo.");
                            }
                        }
                    }
                }

                if (ModelState.IsValid)
                {
                    try
                    {
                        asignacion._id = ObjectId.GenerateNewId().ToString();
                        asignacion.idSql = await _context.SiguienteIdSqlAsync(_context.Asignaciones);
                        asignacion.fechaAsignacion = AerolineaMongoContext.Ahora();
                        asignacion.checkIn = null;
                        await _context.Asignaciones.InsertOneAsync(asignacion);
                        return RedirectToAction("Details", "Reserva", new { id = asignacion.reservaId });
                    }
                    catch (MongoWriteException ex)
                    {
                        ModelState.AddModelError("", AerolineaMongoContext.MensajeError(ex));
                    }
                }

                // Se vuelve a mostrar el formulario con sus listas
                var listaReservas = await _context.Reservas
                    .Find(Builders<Reserva>.Filter.Eq(r => r.estado, "PENDIENTE") | Builders<Reserva>.Filter.Eq("_id", Asignacion.ObjectIdSeguro(asignacion.reservaId)))
                    .SortByDescending(r => r.idSql)
                    .ToListAsync();
                var listaVuelos = await _context.Vuelos
                    .Find((Builders<Vuelo>.Filter.Gte(v => v.fechaOperacion, AerolineaMongoContext.SoloFecha(DateTime.Today)) & Builders<Vuelo>.Filter.Ne(v => v.aeronave, null)
                            & Builders<Vuelo>.Filter.In(v => v.estado, new[] { "PROGRAMADO", "CONFIRMADO" }))
                        | Builders<Vuelo>.Filter.Eq("_id", Asignacion.ObjectIdSeguro(asignacion.vueloId)))
                    .Sort(Builders<Vuelo>.Sort.Ascending(v => v.fechaOperacion).Ascending(v => v.frecuencia.horaSalida))
                    .ToListAsync();
                var listaPasajeros = await _context.Pasajeros.Find(Builders<Pasajero>.Filter.Empty).SortBy(p => p.apellidos).ToListAsync();
                var vueloElegido = listaVuelos.FirstOrDefault(v => v._id == asignacion.vueloId);
                var aeronaveElegida = vueloElegido?.aeronave == null ? null : await _context.Aeronaves
                    .Find(AerolineaMongoContext.FiltroId<Aeronave>(vueloElegido.aeronave.aeronaveId))
                    .FirstOrDefaultAsync();
                var asientosOcupados = vueloElegido == null ? new HashSet<int>()
                    : (await _context.ObtenerAsignacionesQueOcupanAsync(Builders<Asignacion>.Filter.Eq(a => a.vueloId, vueloElegido._id)))
                        .Select(a => a.numeroAsiento).ToHashSet();

                ViewData["Reservas"] = new SelectList(listaReservas, "_id", "Texto", asignacion.reservaId);
                ViewData["Vuelos"] = new SelectList(listaVuelos, "_id", "Texto", asignacion.vueloId);
                ViewData["Pasajeros"] = new SelectList(listaPasajeros, "_id", "Texto", asignacion.pasajeroId);
                ViewData["Estados"] = new SelectList(await _context.ObtenerCatalogoAsync("EstadoAsignacion"), "codigo", "descripcion", asignacion.estado);
                ViewData["Asientos"] = Asignacion.OpcionesAsientos(aeronaveElegida, asientosOcupados, asignacion.numeroAsiento);
                return View(asignacion);
            }
            catch (MongoException ex)
            {
                // Falla al consultar la base: mensaje sin detalles tecnicos
                _logger.LogError(ex, "Error al registrar la asignacion.");
                TempData["Error"] = "No se pudo registrar la asignación. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // ======================= EDITAR =======================

        // GET: Asignacion/Edit/5
        [AutorizarPermiso(ModulosSistema.Asignaciones, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> Edit(string id)
        {
            try
            {
                var asignacion = await _context.Asignaciones
                    .Find(AerolineaMongoContext.FiltroId<Asignacion>(id))
                    .FirstOrDefaultAsync();
                if (asignacion == null)
                {
                    return NotFound();
                }

                // Reserva, vuelo y pasajero no cambian: se muestran como texto de solo lectura
                var reserva = await _context.Reservas.Find(AerolineaMongoContext.FiltroId<Reserva>(asignacion.reservaId)).FirstOrDefaultAsync();
                var vuelo = await _context.Vuelos.Find(AerolineaMongoContext.FiltroId<Vuelo>(asignacion.vueloId)).FirstOrDefaultAsync();
                var pasajero = await _context.Pasajeros.Find(AerolineaMongoContext.FiltroId<Pasajero>(asignacion.pasajeroId)).FirstOrDefaultAsync();
                var aeronave = vuelo?.aeronave == null ? null : await _context.Aeronaves
                    .Find(AerolineaMongoContext.FiltroId<Aeronave>(vuelo.aeronave.aeronaveId))
                    .FirstOrDefaultAsync();
                var ocupados = (await _context.ObtenerAsignacionesQueOcupanAsync(Builders<Asignacion>.Filter.Eq(a => a.vueloId, asignacion.vueloId)))
                    .Where(a => a._id != asignacion._id)
                    .Select(a => a.numeroAsiento)
                    .ToHashSet();

                ViewData["ReservaTexto"] = reserva?.Texto;
                ViewData["VueloTexto"] = vuelo?.Texto;
                ViewData["PasajeroTexto"] = pasajero?.Texto;
                ViewData["Estados"] = new SelectList(await _context.ObtenerCatalogoAsync("EstadoAsignacion"), "codigo", "descripcion", asignacion.estado);
                ViewData["Asientos"] = Asignacion.OpcionesAsientos(aeronave, ocupados, asignacion.numeroAsiento);
                return View(asignacion);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al abrir la asignacion para editar.");
                TempData["Error"] = "No se pudo abrir la asignación. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Asignacion/Edit/5  (cambia asiento, importe o estado; reserva, vuelo y pasajero no cambian)
        [AutorizarPermiso(ModulosSistema.Asignaciones, AccionesPermiso.Actualizar)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, [Bind("_id,reservaId,vueloId,pasajeroId,numeroAsiento,importeTramo,estado")] Asignacion asignacion)
        {
            try
            {
                var original = await _context.Asignaciones
                    .Find(AerolineaMongoContext.FiltroId<Asignacion>(id))
                    .FirstOrDefaultAsync();
                if (id != asignacion._id || original == null)
                {
                    return NotFound();
                }

                asignacion.reservaId = original.reservaId;
                asignacion.vueloId = original.vueloId;
                asignacion.pasajeroId = original.pasajeroId;

                var reserva = await _context.Reservas.Find(AerolineaMongoContext.FiltroId<Reserva>(asignacion.reservaId)).FirstOrDefaultAsync();
                var vuelo = await _context.Vuelos.Find(AerolineaMongoContext.FiltroId<Vuelo>(asignacion.vueloId)).FirstOrDefaultAsync();
                var pasajero = await _context.Pasajeros.Find(AerolineaMongoContext.FiltroId<Pasajero>(asignacion.pasajeroId)).FirstOrDefaultAsync();
                var aeronave = vuelo?.aeronave == null ? null : await _context.Aeronaves
                    .Find(AerolineaMongoContext.FiltroId<Aeronave>(vuelo.aeronave.aeronaveId))
                    .FirstOrDefaultAsync();
                // Asientos que ocupan inventario en el vuelo, sin contar esta misma asignacion
                var ocupados = (await _context.ObtenerAsignacionesQueOcupanAsync(Builders<Asignacion>.Filter.Eq(a => a.vueloId, asignacion.vueloId)))
                    .Where(a => a._id != original._id)
                    .ToList();

                var estadosQueOcupan = await _context.EstadosQueOcupanAsync();
                var motivo = Asignacion.MotivoNoCambiarEstado(original.estado, asignacion.estado, estadosQueOcupan);
                if (motivo != null)
                {
                    ModelState.AddModelError("estado", motivo);
                }
                if (ModelState.IsValid)
                {
                    // ---------- Reglas que necesitan la base (la logica del asiento esta en Asignacion_Calculos) ----------
                    if (!await _context.Catalogos.Find(c => c.tipo == "EstadoAsignacion" && c.codigo == asignacion.estado).AnyAsync())
                    {
                        ModelState.AddModelError("estado", "Seleccione un estado válido.");
                    }
                    if (reserva == null || vuelo == null || pasajero == null)
                    {
                        ModelState.AddModelError("", "Seleccione reserva, vuelo y pasajero válidos.");
                    }
                    // Solo se revisa el cupo si el asiento ocupa inventario (PENDIENTE o CONFIRMADA)
                    else if (estadosQueOcupan.Contains(asignacion.estado))
                    {
                        foreach (var error in asignacion.ValidarAsiento(vuelo, aeronave, ocupados))
                        {
                            ModelState.AddModelError("", error);
                        }
                        // El titular no tiene otra reserva activa con asientos en el mismo vuelo
                        var otrasReservas = ocupados.Where(a => a.reservaId != reserva._id).Select(a => a.reservaId).Distinct().ToList();
                        if (otrasReservas.Count > 0 && await _context.Reservas.Find(Builders<Reserva>.Filter.In(r => r._id, otrasReservas) &
                                Builders<Reserva>.Filter.Eq(r => r.usuarioId, reserva.usuarioId) &
                                Builders<Reserva>.Filter.In(r => r.estado, new[] { "PENDIENTE", "CONFIRMADA" })).AnyAsync())
                        {
                            ModelState.AddModelError("", "El titular ya tiene otra reserva activa en ese vuelo.");
                        }
                    }
                }

                if (ModelState.IsValid)
                {
                    try
                    {
                        asignacion.idSql = original.idSql;
                        asignacion.fechaAsignacion = original.fechaAsignacion;
                        asignacion.checkIn = original.checkIn;
                        await _context.Asignaciones.ReplaceOneAsync(AerolineaMongoContext.FiltroId<Asignacion>(id), asignacion);
                        return RedirectToAction("Details", "Reserva", new { id = asignacion.reservaId });
                    }
                    catch (MongoWriteException ex)
                    {
                        ModelState.AddModelError("", AerolineaMongoContext.MensajeError(ex));
                    }
                }

                ViewData["ReservaTexto"] = reserva?.Texto;
                ViewData["VueloTexto"] = vuelo?.Texto;
                ViewData["PasajeroTexto"] = pasajero?.Texto;
                ViewData["Estados"] = new SelectList(await _context.ObtenerCatalogoAsync("EstadoAsignacion"), "codigo", "descripcion", asignacion.estado);
                ViewData["Asientos"] = Asignacion.OpcionesAsientos(aeronave, ocupados.Select(a => a.numeroAsiento).ToHashSet(), asignacion.numeroAsiento);
                return View(asignacion);
            }
            catch (MongoException ex)
            {
                // Falla al consultar la base: mensaje sin detalles tecnicos
                _logger.LogError(ex, "Error al actualizar la asignacion.");
                TempData["Error"] = "No se pudo actualizar la asignación. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // ======================= ELIMINAR =======================

        // GET: Asignacion/Delete/5
        [AutorizarPermiso(ModulosSistema.Asignaciones, AccionesPermiso.Eliminar)]
        public async Task<IActionResult> Delete(string id)
        {
            try
            {
                var asignacion = await _context.Asignaciones
                    .Find(AerolineaMongoContext.FiltroId<Asignacion>(id))
                    .FirstOrDefaultAsync();
                if (asignacion == null)
                {
                    return NotFound();
                }
                asignacion.Reserva = await _context.Reservas.Find(AerolineaMongoContext.FiltroId<Reserva>(asignacion.reservaId)).FirstOrDefaultAsync();
                asignacion.Pasajero = await _context.Pasajeros.Find(AerolineaMongoContext.FiltroId<Pasajero>(asignacion.pasajeroId)).FirstOrDefaultAsync();
                asignacion.Vuelo = await _context.Vuelos.Find(AerolineaMongoContext.FiltroId<Vuelo>(asignacion.vueloId)).FirstOrDefaultAsync();
                return View(asignacion);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al abrir la asignacion para eliminar.");
                TempData["Error"] = "No se pudo abrir la asignación. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Asignacion/Delete/5
        [AutorizarPermiso(ModulosSistema.Asignaciones, AccionesPermiso.Eliminar)]
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            try
            {
                var asignacion = await _context.Asignaciones
                    .Find(AerolineaMongoContext.FiltroId<Asignacion>(id))
                    .FirstOrDefaultAsync();
                if (asignacion == null)
                {
                    return NotFound();
                }
                if (asignacion.estado == "CONFIRMADA" || asignacion.checkIn != null)
                {
                    asignacion.Reserva = await _context.Reservas.Find(AerolineaMongoContext.FiltroId<Reserva>(asignacion.reservaId)).FirstOrDefaultAsync();
                    asignacion.Pasajero = await _context.Pasajeros.Find(AerolineaMongoContext.FiltroId<Pasajero>(asignacion.pasajeroId)).FirstOrDefaultAsync();
                    asignacion.Vuelo = await _context.Vuelos.Find(AerolineaMongoContext.FiltroId<Vuelo>(asignacion.vueloId)).FirstOrDefaultAsync();
                    ModelState.AddModelError("", "Un asiento confirmado o con check-in no se elimina: cambie su estado a CANCELADA.");
                    return View("Delete", asignacion);
                }
                await _context.Asignaciones.DeleteOneAsync(AerolineaMongoContext.FiltroId<Asignacion>(id));
                return RedirectToAction("Details", "Reserva", new { id = asignacion.reservaId });
            }
            catch (MongoException ex)
            {
                // Mensaje sin detalles tecnicos
                _logger.LogError(ex, "Error al eliminar la asignacion.");
                TempData["Error"] = "No se pudo eliminar el registro. Intente de nuevo.";
                return RedirectToAction(nameof(Delete), new { id });
            }
        }

        // ======================= CHECK-IN =======================

        // POST: Asignacion/CheckIn/5
        [AutorizarPermiso(ModulosSistema.Asignaciones, AccionesPermiso.Actualizar)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CheckIn(string id)
        {
            try
            {
                var asignacion = await _context.Asignaciones
                    .Find(AerolineaMongoContext.FiltroId<Asignacion>(id))
                    .FirstOrDefaultAsync();
                if (asignacion == null)
                {
                    return NotFound();
                }

                var reserva = await _context.Reservas
                    .Find(AerolineaMongoContext.FiltroId<Reserva>(asignacion.reservaId))
                    .FirstOrDefaultAsync();
                var vuelo = await _context.Vuelos
                    .Find(AerolineaMongoContext.FiltroId<Vuelo>(asignacion.vueloId))
                    .FirstOrDefaultAsync();
                var motivo = asignacion.MotivoNoCheckIn(reserva, vuelo);
                if (motivo != null)
                {
                    TempData["Error"] = motivo;
                    return RedirectToAction(nameof(Details), new { id });
                }

                var checkIn = new CheckInAsignacion
                {
                    idSql = await _context.SiguienteIdSqlAsync(_context.Asignaciones, null, "checkIn.idSql"),
                    fechaRegistro = AerolineaMongoContext.Ahora(),
                    estado = "COMPLETADO"
                };
                await _context.Asignaciones.UpdateManyAsync(Builders<Asignacion>.Filter.Eq(a => a._id, id), Builders<Asignacion>.Update.Set(a => a.checkIn, checkIn));
                TempData["Mensaje"] = "Check-in registrado.";
            }
            catch (MongoException)
            {
                TempData["Error"] = "No se pudo guardar el cambio. Intente de nuevo.";
            }
            return RedirectToAction(nameof(Details), new { id });
        }

        // POST: Asignacion/AnularCheckIn/5
        [AutorizarPermiso(ModulosSistema.Asignaciones, AccionesPermiso.Actualizar)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AnularCheckIn(string id)
        {
            try
            {
                var asignacion = await _context.Asignaciones
                    .Find(AerolineaMongoContext.FiltroId<Asignacion>(id))
                    .FirstOrDefaultAsync();
                if (asignacion == null || asignacion.checkIn == null)
                {
                    return NotFound();
                }
                await _context.Asignaciones.UpdateManyAsync(Builders<Asignacion>.Filter.Eq(a => a._id, id), Builders<Asignacion>.Update.Set(a => a.checkIn!.estado, "ANULADO"));
                TempData["Mensaje"] = "Check-in anulado.";
            }
            catch (MongoException)
            {
                TempData["Error"] = "No se pudo guardar el cambio. Intente de nuevo.";
            }
            return RedirectToAction(nameof(Details), new { id });
        }
    }
}
