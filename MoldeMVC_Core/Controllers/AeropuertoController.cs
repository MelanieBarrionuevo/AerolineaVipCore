using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Utilitarios.Filters;
using MoldeMVC_Core.Utilitarios.Services;
using MoldeMVC_Core.Models;

namespace MoldeMVC_Core.Controllers
{
    [Authorize]
    public class AeropuertoController : Controller
    {
        // Contexto de MongoDB (Scoped): un IMongoCollection por coleccion; usa el MongoClient Singleton
        private readonly AerolineaMongoContext _context;
        private readonly ServicioPermisos _permisos;
        private readonly ILogger<AeropuertoController> _logger;

        public AeropuertoController(AerolineaMongoContext context, ServicioPermisos permisos, ILogger<AeropuertoController> logger)
        {
            _context = context;
            _permisos = permisos;
            _logger = logger;
        }

        // ======================= LISTAR Y DETALLE =======================

        // GET: Aeropuerto
        [AutorizarPermiso(ModulosSistema.Aeropuertos, AccionesPermiso.Ver)]
        public async Task<IActionResult> Index()
        {
            try
            {
                var aeropuertos = await _context.Aeropuertos
                    .Find(Builders<Aeropuerto>.Filter.Empty)
                    .SortBy(a => a.codigoIATA)
                    .ToListAsync();
                ViewData["PuedeCrear"] = await _permisos.TienePermisoAsync(User, ModulosSistema.Aeropuertos, AccionesPermiso.Crear);
                ViewData["PuedeActualizar"] = await _permisos.TienePermisoAsync(User, ModulosSistema.Aeropuertos, AccionesPermiso.Actualizar);
                ViewData["PuedeEliminar"] = await _permisos.TienePermisoAsync(User, ModulosSistema.Aeropuertos, AccionesPermiso.Eliminar);
                return View(aeropuertos);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al listar los aeropuertos.");
                TempData["Error"] = "No se pudieron consultar los aeropuertos. Intente de nuevo.";
                return RedirectToAction("Index", "Home");
            }
        }

        // GET: Aeropuerto/Details/5
        [AutorizarPermiso(ModulosSistema.Aeropuertos, AccionesPermiso.Ver)]
        public async Task<IActionResult> Details(string id)
        {
            try
            {
                var aeropuerto = await _context.Aeropuertos
                    .Find(AerolineaMongoContext.FiltroId<Aeropuerto>(id))
                    .FirstOrDefaultAsync();
                if (aeropuerto == null)
                {
                    return NotFound();
                }
                ViewData["PuedeActualizar"] = await _permisos.TienePermisoAsync(User, ModulosSistema.Aeropuertos, AccionesPermiso.Actualizar);
                return View(aeropuerto);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al consultar el aeropuerto.");
                TempData["Error"] = "No se pudo consultar el aeropuerto. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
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
            if (ModelState.IsValid)
            {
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
                }
                catch (MongoException ex)
                {
                    _logger.LogError(ex, "Error al registrar el aeropuerto.");
                    ModelState.AddModelError("", "No se pudo guardar el registro. Intente de nuevo.");
                }
            }
            return View(aeropuerto);
        }

        // ======================= EDITAR =======================

        // GET: Aeropuerto/Edit/5
        [AutorizarPermiso(ModulosSistema.Aeropuertos, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> Edit(string id)
        {
            try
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
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al abrir el aeropuerto para editar.");
                TempData["Error"] = "No se pudo abrir el aeropuerto. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Aeropuerto/Edit/5
        [AutorizarPermiso(ModulosSistema.Aeropuertos, AccionesPermiso.Actualizar)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, [Bind("_id,codigoIATA,nombre,localidad,activo")] Aeropuerto aeropuerto)
        {
            try
            {
                var original = await _context.Aeropuertos
                    .Find(AerolineaMongoContext.FiltroId<Aeropuerto>(id))
                    .FirstOrDefaultAsync();
                if (id != aeropuerto._id || original == null)
                {
                    return NotFound();
                }

                if (ModelState.IsValid)
                {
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
                    }
                }
                return View(aeropuerto);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al actualizar el aeropuerto.");
                TempData["Error"] = "No se pudo actualizar el aeropuerto. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // ======================= ELIMINAR =======================

        // GET: Aeropuerto/Delete/5
        [AutorizarPermiso(ModulosSistema.Aeropuertos, AccionesPermiso.Eliminar)]
        public async Task<IActionResult> Delete(string id)
        {
            try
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
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al abrir el aeropuerto para eliminar.");
                TempData["Error"] = "No se pudo abrir el aeropuerto. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Aeropuerto/Delete/5
        [AutorizarPermiso(ModulosSistema.Aeropuertos, AccionesPermiso.Eliminar)]
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            try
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

                await _context.Aeropuertos.DeleteOneAsync(AerolineaMongoContext.FiltroId<Aeropuerto>(id));
                return RedirectToAction(nameof(Index));
            }
            catch (MongoException ex)
            {
                // Mensaje sin detalles tecnicos
                _logger.LogError(ex, "Error al eliminar el aeropuerto.");
                TempData["Error"] = "No se pudo eliminar el registro. Intente de nuevo.";
                return RedirectToAction(nameof(Delete), new { id });
            }
        }
    }
}
