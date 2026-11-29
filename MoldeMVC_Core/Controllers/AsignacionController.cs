using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using MongoDB.Bson;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Utilitarios.Filters;
using MoldeMVC_Core.Models;

namespace MoldeMVC_Core.Controllers
{
    // Reserva + pasajero + vuelo + asiento, con el check-in embebido
    [Authorize]
    public class AsignacionController : Controller
    {
        // Contexto de MongoDB (Scoped): un IMongoCollection por coleccion; usa el MongoClient Singleton
        private readonly AerolineaMongoContext _context;

        public AsignacionController(AerolineaMongoContext context)
        {
            _context = context;
        }

        // ======================= LISTAR Y DETALLE =======================

        // GET: Asignacion
        [AutorizarPermiso(ModulosSistema.Asignaciones, AccionesPermiso.Ver)]
        public async Task<IActionResult> Index()
        {
            var asignaciones = await _context.Asignaciones
                .Find(Builders<Asignacion>.Filter.Empty)
                .SortByDescending(a => a.fechaAsignacion)
                .ToListAsync();
            await CargarReferenciasAsync(asignaciones);
            return View(asignaciones);
        }

        // GET: Asignacion/Details/5  (pantalla 15: check-in)
        [AutorizarPermiso(ModulosSistema.Asignaciones, AccionesPermiso.Ver)]
        public async Task<IActionResult> Details(string id)
        {
            var asignacion = await _context.Asignaciones
                .Find(AerolineaMongoContext.FiltroId<Asignacion>(id))
                .FirstOrDefaultAsync();
            if (asignacion == null)
            {
                return NotFound();
            }
            await CargarReferenciasAsync(new List<Asignacion> { asignacion });
            return View(asignacion);
        }

        // ======================= CREAR =======================

        // GET: Asignacion/Create?reservaId=...&vueloId=...  (pantallas 8 y 9)
        [AutorizarPermiso(ModulosSistema.Asignaciones, AccionesPermiso.Crear)]
        public async Task<IActionResult> Create(string? reservaId, string? vueloId)
        {
            var asignacion = new Asignacion { reservaId = reservaId ?? "", vueloId = vueloId ?? "", estado = "PENDIENTE" };
            var vuelo = await _context.Vuelos
                .Find(AerolineaMongoContext.FiltroId<Vuelo>(vueloId))
                .FirstOrDefaultAsync();
            if (vuelo != null)
            {
                asignacion.importeTramo = vuelo.ruta.tarifaReferencial;
            }
            await CargarListasAsync(asignacion);
            return View(asignacion);
        }

        // POST: Asignacion/Create
        [AutorizarPermiso(ModulosSistema.Asignaciones, AccionesPermiso.Crear)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("reservaId,vueloId,pasajeroId,numeroAsiento,importeTramo,estado")] Asignacion asignacion)
        {
            asignacion.estado = "PENDIENTE";
            if (ModelState.IsValid)
            {
                var reserva = await ValidarAsync(asignacion, null);
                if (reserva != null && reserva.estado != "PENDIENTE")
                {
                    ModelState.AddModelError("reservaId", "Solo se agregan asientos a reservas pendientes de pago.");
                }
            }
            if (!ModelState.IsValid)
            {
                await CargarListasAsync(asignacion);
                return View(asignacion);
            }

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
                await CargarListasAsync(asignacion);
                return View(asignacion);
            }
        }

        // ======================= EDITAR =======================

        // GET: Asignacion/Edit/5
        [AutorizarPermiso(ModulosSistema.Asignaciones, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> Edit(string id)
        {
            var asignacion = await _context.Asignaciones
                .Find(AerolineaMongoContext.FiltroId<Asignacion>(id))
                .FirstOrDefaultAsync();
            if (asignacion == null)
            {
                return NotFound();
            }
            await CargarListasAsync(asignacion);
            return View(asignacion);
        }

        // POST: Asignacion/Edit/5  (cambia asiento, importe o estado; reserva, vuelo y pasajero no cambian)
        [AutorizarPermiso(ModulosSistema.Asignaciones, AccionesPermiso.Actualizar)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, [Bind("_id,reservaId,vueloId,pasajeroId,numeroAsiento,importeTramo,estado")] Asignacion asignacion)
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

            var estadosQueOcupan = await _context.EstadosQueOcupanAsync();
            if (!estadosQueOcupan.Contains(original.estado) && asignacion.estado != original.estado)
            {
                ModelState.AddModelError("estado", "Un asiento cancelado o liberado no se reactiva: agregue el pasajero de nuevo.");
            }
            if (original.estado == "CONFIRMADA" && asignacion.estado == "PENDIENTE")
            {
                ModelState.AddModelError("estado", "Un asiento confirmado no vuelve a pendiente.");
            }
            if (ModelState.IsValid)
            {
                await ValidarAsync(asignacion, original);
            }
            if (!ModelState.IsValid)
            {
                await CargarListasAsync(asignacion);
                return View(asignacion);
            }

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
                await CargarListasAsync(asignacion);
                return View(asignacion);
            }
        }

        // ======================= ELIMINAR =======================

        // GET: Asignacion/Delete/5
        [AutorizarPermiso(ModulosSistema.Asignaciones, AccionesPermiso.Eliminar)]
        public async Task<IActionResult> Delete(string id)
        {
            var asignacion = await _context.Asignaciones
                .Find(AerolineaMongoContext.FiltroId<Asignacion>(id))
                .FirstOrDefaultAsync();
            if (asignacion == null)
            {
                return NotFound();
            }
            await CargarReferenciasAsync(new List<Asignacion> { asignacion });
            return View(asignacion);
        }

        // POST: Asignacion/Delete/5
        [AutorizarPermiso(ModulosSistema.Asignaciones, AccionesPermiso.Eliminar)]
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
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
                await CargarReferenciasAsync(new List<Asignacion> { asignacion });
                ModelState.AddModelError("", "Un asiento confirmado o con check-in no se elimina: cambie su estado a CANCELADA.");
                return View("Delete", asignacion);
            }

            try
            {
                await _context.Asignaciones.DeleteOneAsync(AerolineaMongoContext.FiltroId<Asignacion>(id));
                return RedirectToAction("Details", "Reserva", new { id = asignacion.reservaId });
            }
            catch (MongoException)
            {
                // RT-08: mensaje sin detalles tecnicos
                ModelState.AddModelError("", "No se pudo eliminar el registro. Intente de nuevo.");
                return View("Delete", asignacion);
            }
        }

        // ======================= CHECK-IN =======================

        // POST: Asignacion/CheckIn/5  (RF-035)
        [AutorizarPermiso(ModulosSistema.Asignaciones, AccionesPermiso.Actualizar)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CheckIn(string id)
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
            try
            {
                await _context.Asignaciones.UpdateManyAsync(Builders<Asignacion>.Filter.Eq(a => a._id, id), Builders<Asignacion>.Update.Set(a => a.checkIn, checkIn));
                TempData["Mensaje"] = "Check-in registrado.";
            }
            catch (MongoException)
            {
                TempData["Error"] = "No se pudo guardar el cambio. Intente de nuevo.";
                return RedirectToAction(nameof(Details), new { id });
            }
            return RedirectToAction(nameof(Details), new { id });
        }

        // POST: Asignacion/AnularCheckIn/5
        [AutorizarPermiso(ModulosSistema.Asignaciones, AccionesPermiso.Actualizar)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AnularCheckIn(string id)
        {
            var asignacion = await _context.Asignaciones
                .Find(AerolineaMongoContext.FiltroId<Asignacion>(id))
                .FirstOrDefaultAsync();
            if (asignacion == null || asignacion.checkIn == null)
            {
                return NotFound();
            }
            try
            {
                await _context.Asignaciones.UpdateManyAsync(Builders<Asignacion>.Filter.Eq(a => a._id, id), Builders<Asignacion>.Update.Set(a => a.checkIn!.estado, "ANULADO"));
                TempData["Mensaje"] = "Check-in anulado.";
            }
            catch (MongoException)
            {
                TempData["Error"] = "No se pudo guardar el cambio. Intente de nuevo.";
                return RedirectToAction(nameof(Details), new { id });
            }
            return RedirectToAction(nameof(Details), new { id });
        }

        // ======================= METODOS DE APOYO =======================

        // Reglas que necesitan la base (la logica del asiento esta en Asignacion_Calculos)
        private async Task<Reserva?> ValidarAsync(Asignacion asignacion, Asignacion? original)
        {
            if (!await _context.Catalogos.Find(c => c.tipo == "EstadoAsignacion" && c.codigo == asignacion.estado).AnyAsync())
            {
                ModelState.AddModelError("estado", "Seleccione un estado válido.");
            }

            var reserva = await _context.Reservas
                .Find(AerolineaMongoContext.FiltroId<Reserva>(asignacion.reservaId))
                .FirstOrDefaultAsync();
            var vuelo = await _context.Vuelos
                .Find(AerolineaMongoContext.FiltroId<Vuelo>(asignacion.vueloId))
                .FirstOrDefaultAsync();
            var pasajero = await _context.Pasajeros
                .Find(AerolineaMongoContext.FiltroId<Pasajero>(asignacion.pasajeroId))
                .FirstOrDefaultAsync();
            if (reserva == null || vuelo == null || pasajero == null)
            {
                ModelState.AddModelError("", "Seleccione reserva, vuelo y pasajero válidos.");
                return reserva;
            }
            if (original == null && (vuelo.estado == "CANCELADO" || vuelo.estado == "COMPLETADO" || vuelo.fechaOperacion.Date < DateTime.Today))
            {
                ModelState.AddModelError("vueloId", "Ese vuelo ya no admite reservas.");
            }

            // Solo se revisa el cupo si el asiento ocupa inventario (PENDIENTE o CONFIRMADA)
            var estadosQueOcupan = await _context.EstadosQueOcupanAsync();
            if (!estadosQueOcupan.Contains(asignacion.estado))
            {
                return reserva;
            }

            Aeronave? aeronave = vuelo.aeronave == null ? null : await _context.Aeronaves
                .Find(AerolineaMongoContext.FiltroId<Aeronave>(vuelo.aeronave.aeronaveId))
                .FirstOrDefaultAsync();
            var ocupados = (await _context.ObtenerAsignacionesQueOcupanAsync(Builders<Asignacion>.Filter.Eq(a => a.vueloId, vuelo._id)))
                .Where(a => a._id != original?._id)
                .ToList();

            // RF-013 / RF-015 / RF-017 (logica en Asignacion_Calculos)
            foreach (var error in asignacion.ValidarAsiento(vuelo, aeronave, ocupados))
            {
                ModelState.AddModelError("", error);
            }

            // RF-022: el titular no tiene otra reserva activa con asientos en el mismo vuelo
            var otrasReservas = ocupados.Where(a => a.reservaId != reserva._id).Select(a => a.reservaId).Distinct().ToList();
            if (otrasReservas.Count > 0 && await _context.Reservas.Find(Builders<Reserva>.Filter.In(r => r._id, otrasReservas) &
                    Builders<Reserva>.Filter.Eq(r => r.usuarioId, reserva.usuarioId) &
                    Builders<Reserva>.Filter.In(r => r.estado, new[] { "PENDIENTE", "CONFIRMADA" })).AnyAsync())
            {
                ModelState.AddModelError("", "El titular ya tiene otra reserva activa en ese vuelo (RF-022).");
            }
            return reserva;
        }

        private async Task CargarListasAsync(Asignacion asignacion)
        {
            var reservas = await _context.Reservas
                .Find(Builders<Reserva>.Filter.Eq(r => r.estado, "PENDIENTE") | Builders<Reserva>.Filter.Eq("_id", ObjectIdSeguro(asignacion.reservaId)))
                .SortByDescending(r => r.idSql)
                .ToListAsync();
            ViewData["Reservas"] = new SelectList(reservas, "_id", "Texto", asignacion.reservaId);

            var hoy = AerolineaMongoContext.SoloFecha(DateTime.Today);
            var vuelos = await _context.Vuelos.Find((Builders<Vuelo>.Filter.Gte(v => v.fechaOperacion, hoy) & Builders<Vuelo>.Filter.Ne(v => v.aeronave, null)
                    & Builders<Vuelo>.Filter.In(v => v.estado, new[] { "PROGRAMADO", "CONFIRMADO" }))
                | Builders<Vuelo>.Filter.Eq("_id", ObjectIdSeguro(asignacion.vueloId))).Sort(Builders<Vuelo>.Sort.Ascending(v => v.fechaOperacion).Ascending(v => v.frecuencia.horaSalida)).ToListAsync();
            ViewData["Vuelos"] = new SelectList(vuelos, "_id", "Texto", asignacion.vueloId);

            var pasajeros = await _context.Pasajeros
                .Find(Builders<Pasajero>.Filter.Empty)
                .SortBy(p => p.apellidos)
                .ToListAsync();
            ViewData["Pasajeros"] = new SelectList(pasajeros, "_id", "Texto", asignacion.pasajeroId);
            ViewData["Estados"] = new SelectList(await _context.ObtenerCatalogoAsync("EstadoAsignacion"), "codigo", "descripcion", asignacion.estado);

            // Asientos del vuelo elegido marcando los ocupados
            var asientos = new List<SelectListItem>();
            var vuelo = vuelos.FirstOrDefault(v => v._id == asignacion.vueloId);
            if (vuelo?.aeronave != null)
            {
                var aeronave = await _context.Aeronaves
                    .Find(AerolineaMongoContext.FiltroId<Aeronave>(vuelo.aeronave.aeronaveId))
                    .FirstOrDefaultAsync();
                var ocupados = (await _context.ObtenerAsignacionesQueOcupanAsync(Builders<Asignacion>.Filter.Eq(a => a.vueloId, vuelo._id)))
                    .Where(a => a._id != asignacion._id)
                    .Select(a => a.numeroAsiento)
                    .ToHashSet();
                foreach (var s in aeronave?.asientos.OrderBy(a => a.numeroAsiento) ?? Enumerable.Empty<AsientoAeronave>())
                {
                    var ocupado = ocupados.Contains(s.numeroAsiento);
                    asientos.Add(new SelectListItem(s.numeroAsiento + " · " + s.codigo + (ocupado ? " (ocupado)" : " (libre)"),
                        s.numeroAsiento.ToString(), s.numeroAsiento == asignacion.numeroAsiento, ocupado));
                }
            }
            ViewData["Asientos"] = asientos;
        }

        private async Task CargarReferenciasAsync(List<Asignacion> asignaciones)
        {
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
        }

        // Un texto vacio no se puede convertir a ObjectId: se usa uno que no existe
        private static string ObjectIdSeguro(string? id) =>
            ObjectId.TryParse(id, out _) ? id! : ObjectId.Empty.ToString();
    }
}
