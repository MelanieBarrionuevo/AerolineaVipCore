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
    public class AeropuertoController : Controller
    {
        // Contexto de MongoDB (Scoped): un IMongoCollection por coleccion; usa el MongoClient Singleton
        private readonly AerolineaMongoContext _context;

        public AeropuertoController(AerolineaMongoContext context)
        {
            _context = context;
        }

        // ======================= LISTAR Y DETALLE =======================

        // GET: Aeropuerto
        [AutorizarPermiso(ModulosSistema.Aeropuertos, AccionesPermiso.Ver)]
        public async Task<IActionResult> Index()
        {
            var aeropuertos = await _context.Aeropuertos
                .Find(Builders<Aeropuerto>.Filter.Empty)
                .SortBy(a => a.codigoIATA)
                .ToListAsync();
            return View(aeropuertos);
        }

        // GET: Aeropuerto/Details/5
        [AutorizarPermiso(ModulosSistema.Aeropuertos, AccionesPermiso.Ver)]
        public async Task<IActionResult> Details(string id)
        {
            var aeropuerto = await _context.Aeropuertos
                .Find(AerolineaMongoContext.FiltroId<Aeropuerto>(id))
                .FirstOrDefaultAsync();
            if (aeropuerto == null)
            {
                return NotFound();
            }
            return View(aeropuerto);
        }

        // ======================= CREAR =======================

        // GET: Aeropuerto/Create
        [AutorizarPermiso(ModulosSistema.Aeropuertos, AccionesPermiso.Crear)]
        public async Task<IActionResult> Create()
        {
            // No consulta datos: no hay nada que esperar
            await Task.CompletedTask;
            return View(new Aeropuerto());
        }

        // POST: Aeropuerto/Create
        [AutorizarPermiso(ModulosSistema.Aeropuertos, AccionesPermiso.Crear)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("codigoIATA,nombre,localidad,activo")] Aeropuerto aeropuerto)
        {
            if (!ModelState.IsValid)
            {
                return View(aeropuerto);
            }

            try
            {
                aeropuerto._id = ObjectId.GenerateNewId().ToString();
                aeropuerto.idSql = await _context.SiguienteIdSqlAsync(_context.Aeropuertos);
                aeropuerto.Normalizar();
                await _context.Aeropuertos.InsertOneAsync(aeropuerto);
                return RedirectToAction(nameof(Index));
            }
            catch (MongoWriteException ex)
            {
                ModelState.AddModelError("", AerolineaMongoContext.MensajeError(ex));
                return View(aeropuerto);
            }
        }

        // ======================= EDITAR =======================

        // GET: Aeropuerto/Edit/5
        [AutorizarPermiso(ModulosSistema.Aeropuertos, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> Edit(string id)
        {
            var aeropuerto = await _context.Aeropuertos
                .Find(AerolineaMongoContext.FiltroId<Aeropuerto>(id))
                .FirstOrDefaultAsync();
            if (aeropuerto == null)
            {
                return NotFound();
            }
            return View(aeropuerto);
        }

        // POST: Aeropuerto/Edit/5
        [AutorizarPermiso(ModulosSistema.Aeropuertos, AccionesPermiso.Actualizar)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, [Bind("_id,codigoIATA,nombre,localidad,activo")] Aeropuerto aeropuerto)
        {
            var original = await _context.Aeropuertos
                .Find(AerolineaMongoContext.FiltroId<Aeropuerto>(id))
                .FirstOrDefaultAsync();
            if (id != aeropuerto._id || original == null)
            {
                return NotFound();
            }
            if (!ModelState.IsValid)
            {
                return View(aeropuerto);
            }

            try
            {
                aeropuerto.idSql = original.idSql;
                aeropuerto.Normalizar();
                await _context.Aeropuertos.ReplaceOneAsync(AerolineaMongoContext.FiltroId<Aeropuerto>(id), aeropuerto);

                // Los datos del aeropuerto van copiados (embebidos) en rutas y vuelos: se actualizan las copias
                var resumen = aeropuerto.Resumen();
                await _context.Rutas.UpdateManyAsync(Builders<Ruta>.Filter.Eq(r => r.origen.aeropuertoId, id), Builders<Ruta>.Update.Set(r => r.origen, resumen));
                await _context.Rutas.UpdateManyAsync(Builders<Ruta>.Filter.Eq(r => r.destino.aeropuertoId, id), Builders<Ruta>.Update.Set(r => r.destino, resumen));
                await _context.Vuelos.UpdateManyAsync(Builders<Vuelo>.Filter.Eq(v => v.ruta.origen.aeropuertoId, id), Builders<Vuelo>.Update.Set(v => v.ruta.origen, resumen));
                await _context.Vuelos.UpdateManyAsync(Builders<Vuelo>.Filter.Eq(v => v.ruta.destino.aeropuertoId, id), Builders<Vuelo>.Update.Set(v => v.ruta.destino, resumen));

                return RedirectToAction(nameof(Index));
            }
            catch (MongoWriteException ex)
            {
                ModelState.AddModelError("", AerolineaMongoContext.MensajeError(ex));
                return View(aeropuerto);
            }
        }

        // ======================= ELIMINAR =======================

        // GET: Aeropuerto/Delete/5
        [AutorizarPermiso(ModulosSistema.Aeropuertos, AccionesPermiso.Eliminar)]
        public async Task<IActionResult> Delete(string id)
        {
            var aeropuerto = await _context.Aeropuertos
                .Find(AerolineaMongoContext.FiltroId<Aeropuerto>(id))
                .FirstOrDefaultAsync();
            if (aeropuerto == null)
            {
                return NotFound();
            }
            return View(aeropuerto);
        }

        // POST: Aeropuerto/Delete/5
        [AutorizarPermiso(ModulosSistema.Aeropuertos, AccionesPermiso.Eliminar)]
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            var aeropuerto = await _context.Aeropuertos
                .Find(AerolineaMongoContext.FiltroId<Aeropuerto>(id))
                .FirstOrDefaultAsync();
            if (aeropuerto == null)
            {
                return NotFound();
            }

            // Mongo no tiene claves foraneas: revisamos las referencias a mano
            if (await _context.Rutas.Find(r => r.origen.aeropuertoId == id || r.destino.aeropuertoId == id).AnyAsync())
            {
                ModelState.AddModelError("", "No se puede eliminar: el aeropuerto se usa en una o más rutas. Puede marcarlo como inactivo.");
                return View("Delete", aeropuerto);
            }

            try
            {
                await _context.Aeropuertos.DeleteOneAsync(AerolineaMongoContext.FiltroId<Aeropuerto>(id));
                return RedirectToAction(nameof(Index));
            }
            catch (MongoException)
            {
                // Mensaje sin detalles tecnicos
                ModelState.AddModelError("", "No se pudo eliminar el registro. Intente de nuevo.");
                return View("Delete", aeropuerto);
            }
        }
    }
}
