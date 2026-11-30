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
    [Authorize]
    public class RutaController : Controller
    {
        // Contexto de MongoDB (Scoped): un IMongoCollection por coleccion; usa el MongoClient Singleton
        private readonly AerolineaMongoContext _context;

        public RutaController(AerolineaMongoContext context)
        {
            _context = context;
        }

        // ======================= LISTAR Y DETALLE =======================

        // GET: Ruta
        [AutorizarPermiso(ModulosSistema.Rutas, AccionesPermiso.Ver)]
        public async Task<IActionResult> Index()
        {
            var rutas = await _context.Rutas
                .Find(Builders<Ruta>.Filter.Empty)
                .SortBy(r => r.idSql)
                .ToListAsync();
            return View(rutas);
        }

        // GET: Ruta/Details/5
        [AutorizarPermiso(ModulosSistema.Rutas, AccionesPermiso.Ver)]
        public async Task<IActionResult> Details(string id)
        {
            var ruta = await _context.Rutas
                .Find(AerolineaMongoContext.FiltroId<Ruta>(id))
                .FirstOrDefaultAsync();
            if (ruta == null)
            {
                return NotFound();
            }
            return View(ruta);
        }

        // ======================= CREAR =======================

        // GET: Ruta/Create
        [AutorizarPermiso(ModulosSistema.Rutas, AccionesPermiso.Crear)]
        public async Task<IActionResult> Create()
        {
            var ruta = new Ruta();
            ruta.frecuencias.Add(new FrecuenciaRuta { diaSemana = 1, horaSalida = "09:00", horaLlegada = "10:00", activa = true });
            await CargarListasAsync(ruta);
            return View(ruta);
        }

        // POST: Ruta/Create
        [AutorizarPermiso(ModulosSistema.Rutas, AccionesPermiso.Crear)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("origen,destino,tarifaReferencial,activa,frecuencias")] Ruta ruta)
        {
            if (ModelState.IsValid)
            {
                await ValidarAsync(ruta, null);
            }
            if (!ModelState.IsValid)
            {
                await CargarListasAsync(ruta);
                return View(ruta);
            }

            try
            {
                ruta._id = ObjectId.GenerateNewId().ToString();
                ruta.idSql = await _context.SiguienteIdSqlAsync(_context.Rutas);
                await NumerarFrecuenciasAsync(ruta);
                await _context.Rutas.InsertOneAsync(ruta);
                return RedirectToAction(nameof(Index));
            }
            catch (MongoWriteException ex)
            {
                ModelState.AddModelError("", AerolineaMongoContext.MensajeError(ex));
                await CargarListasAsync(ruta);
                return View(ruta);
            }
        }

        // ======================= EDITAR =======================

        // GET: Ruta/Edit/5
        [AutorizarPermiso(ModulosSistema.Rutas, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> Edit(string id)
        {
            var ruta = await _context.Rutas
                .Find(AerolineaMongoContext.FiltroId<Ruta>(id))
                .FirstOrDefaultAsync();
            if (ruta == null)
            {
                return NotFound();
            }
            await CargarListasAsync(ruta);
            return View(ruta);
        }

        // POST: Ruta/Edit/5
        [AutorizarPermiso(ModulosSistema.Rutas, AccionesPermiso.Actualizar)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, [Bind("_id,origen,destino,tarifaReferencial,activa,frecuencias")] Ruta ruta)
        {
            var original = await _context.Rutas
                .Find(AerolineaMongoContext.FiltroId<Ruta>(id))
                .FirstOrDefaultAsync();
            if (id != ruta._id || original == null)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                await ValidarAsync(ruta, original);
            }
            if (!ModelState.IsValid)
            {
                await CargarListasAsync(ruta);
                return View(ruta);
            }

            try
            {
                ruta.idSql = original.idSql;
                await NumerarFrecuenciasAsync(ruta);
                await _context.Rutas.ReplaceOneAsync(AerolineaMongoContext.FiltroId<Ruta>(id), ruta);
                return RedirectToAction(nameof(Index));
            }
            catch (MongoWriteException ex)
            {
                ModelState.AddModelError("", AerolineaMongoContext.MensajeError(ex));
                await CargarListasAsync(ruta);
                return View(ruta);
            }
        }

        // ======================= ELIMINAR =======================

        // GET: Ruta/Delete/5
        [AutorizarPermiso(ModulosSistema.Rutas, AccionesPermiso.Eliminar)]
        public async Task<IActionResult> Delete(string id)
        {
            var ruta = await _context.Rutas
                .Find(AerolineaMongoContext.FiltroId<Ruta>(id))
                .FirstOrDefaultAsync();
            if (ruta == null)
            {
                return NotFound();
            }
            return View(ruta);
        }

        // POST: Ruta/Delete/5
        [AutorizarPermiso(ModulosSistema.Rutas, AccionesPermiso.Eliminar)]
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            var ruta = await _context.Rutas
                .Find(AerolineaMongoContext.FiltroId<Ruta>(id))
                .FirstOrDefaultAsync();
            if (ruta == null)
            {
                return NotFound();
            }

            if (await _context.Vuelos.Find(v => v.ruta.rutaId == id).AnyAsync())
            {
                ModelState.AddModelError("", "No se puede eliminar: la ruta tiene vuelos. Puede marcarla como inactiva.");
                return View("Delete", ruta);
            }

            try
            {
                await _context.Rutas.DeleteOneAsync(AerolineaMongoContext.FiltroId<Ruta>(id));
                return RedirectToAction(nameof(Index));
            }
            catch (MongoException)
            {
                // RT-08: mensaje sin detalles tecnicos
                ModelState.AddModelError("", "No se pudo eliminar el registro. Intente de nuevo.");
                return View("Delete", ruta);
            }
        }

        // ======================= METODOS DE APOYO =======================

        // Reglas que necesitan la base: aeropuertos existentes, ruta no repetida y frecuencias con vuelos
        private async Task ValidarAsync(Ruta ruta, Ruta? original)
        {
            var origen = await _context.Aeropuertos
                .Find(AerolineaMongoContext.FiltroId<Aeropuerto>(ruta.origen.aeropuertoId))
                .FirstOrDefaultAsync();
            var destino = await _context.Aeropuertos
                .Find(AerolineaMongoContext.FiltroId<Aeropuerto>(ruta.destino.aeropuertoId))
                .FirstOrDefaultAsync();
            if (origen == null || destino == null)
            {
                ModelState.AddModelError("", "Seleccione aeropuertos válidos.");
                return;
            }
            // Se copian (embeben) los datos de los aeropuertos
            ruta.origen = origen.Resumen();
            ruta.destino = destino.Resumen();

            if (await _context.Rutas.Find(r => r.origen.aeropuertoId == origen._id && r.destino.aeropuertoId == destino._id && r._id != ruta._id).AnyAsync())
            {
                ModelState.AddModelError("", "Ya existe una ruta " + ruta.Codigo + ".");
            }

            // Una frecuencia que ya tiene vuelos no se quita ni cambia de dia u horario
            if (original != null)
            {
                var vuelos = await _context.Vuelos
                    .Find(v => v.ruta.rutaId == original._id)
                    .ToListAsync();
                var usadas = vuelos.Select(v => v.frecuencia.idSql).ToHashSet();
                foreach (var f in original.frecuencias.Where(f => usadas.Contains(f.idSql)))
                {
                    var nueva = ruta.frecuencias.FirstOrDefault(x => x.idSql == f.idSql);
                    if (nueva == null || !nueva.MismoHorario(f))
                    {
                        ModelState.AddModelError("", "La frecuencia del " + f.DiaTexto.ToLower() + " " + f.HorarioTexto + " tiene vuelos programados: no se puede quitar ni cambiar su horario (puede desactivarla).");
                    }
                }
                if (usadas.Count > 0 && (original.origen.aeropuertoId != origen._id || original.destino.aeropuertoId != destino._id))
                {
                    ModelState.AddModelError("", "La ruta tiene vuelos: no se puede cambiar su origen ni su destino.");
                }
            }
        }

        // Las frecuencias nuevas (idSql = 0) reciben su idSql; horas como "09:00:00"
        private async Task NumerarFrecuenciasAsync(Ruta ruta)
        {
            var siguiente = await _context.SiguienteIdSqlAsync(_context.Rutas, "frecuencias");
            foreach (var f in ruta.frecuencias.Where(f => f.idSql == 0))
            {
                f.idSql = siguiente++;
            }
            ruta.NormalizarFrecuencias();
        }

        private async Task CargarListasAsync(Ruta ruta)
        {
            var aeropuertos = await _context.Aeropuertos
                .Find(Builders<Aeropuerto>.Filter.Empty)
                .SortBy(a => a.codigoIATA)
                .ToListAsync();
            ViewData["Origenes"] = new SelectList(aeropuertos, "_id", "Texto", ruta.origen?.aeropuertoId);
            ViewData["Destinos"] = new SelectList(aeropuertos, "_id", "Texto", ruta.destino?.aeropuertoId);
        }
    }
}
