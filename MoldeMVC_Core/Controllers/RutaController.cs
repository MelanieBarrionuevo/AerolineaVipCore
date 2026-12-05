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
    [Authorize]
    public class RutaController : Controller
    {
        // Contexto de MongoDB (Scoped): un IMongoCollection por coleccion; usa el MongoClient Singleton
        private readonly AerolineaMongoContext _context;
        private readonly ServicioPermisos _permisos;
        private readonly ILogger<RutaController> _logger;

        public RutaController(AerolineaMongoContext context, ServicioPermisos permisos, ILogger<RutaController> logger)
        {
            _context = context;
            _permisos = permisos;
            _logger = logger;
        }

        // ======================= LISTAR Y DETALLE =======================

        // GET: Ruta
        [AutorizarPermiso(ModulosSistema.Rutas, AccionesPermiso.Ver)]
        public async Task<IActionResult> Index()
        {
            try
            {
                var rutas = await _context.Rutas
                    .Find(Builders<Ruta>.Filter.Empty)
                    .SortBy(r => r.idSql)
                    .ToListAsync();
                ViewData["PuedeCrear"] = await _permisos.TienePermisoAsync(User, ModulosSistema.Rutas, AccionesPermiso.Crear);
                ViewData["PuedeActualizar"] = await _permisos.TienePermisoAsync(User, ModulosSistema.Rutas, AccionesPermiso.Actualizar);
                ViewData["PuedeEliminar"] = await _permisos.TienePermisoAsync(User, ModulosSistema.Rutas, AccionesPermiso.Eliminar);
                return View(rutas);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al listar las rutas.");
                TempData["Error"] = "No se pudieron consultar las rutas. Intente de nuevo.";
                return RedirectToAction("Index", "Home");
            }
        }

        // GET: Ruta/Details/5
        [AutorizarPermiso(ModulosSistema.Rutas, AccionesPermiso.Ver)]
        public async Task<IActionResult> Details(string id)
        {
            try
            {
                var ruta = await _context.Rutas
                    .Find(AerolineaMongoContext.FiltroId<Ruta>(id))
                    .FirstOrDefaultAsync();
                if (ruta == null)
                {
                    return NotFound();
                }
                ViewData["PuedeActualizar"] = await _permisos.TienePermisoAsync(User, ModulosSistema.Rutas, AccionesPermiso.Actualizar);
                return View(ruta);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al consultar la ruta.");
                TempData["Error"] = "No se pudo consultar la ruta. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // ======================= CREAR =======================

        // GET: Ruta/Create
        [AutorizarPermiso(ModulosSistema.Rutas, AccionesPermiso.Crear)]
        public async Task<IActionResult> Create()
        {
            try
            {
                var ruta = new Ruta();
                ruta.frecuencias.Add(new FrecuenciaRuta { diaSemana = 1, horaSalida = "09:00", horaLlegada = "10:00", activa = true });
                var aeropuertos = await _context.Aeropuertos.Find(Builders<Aeropuerto>.Filter.Empty).SortBy(a => a.codigoIATA).ToListAsync();
                ViewData["Origenes"] = new SelectList(aeropuertos, "_id", "Texto", ruta.origen?.aeropuertoId);
                ViewData["Destinos"] = new SelectList(aeropuertos, "_id", "Texto", ruta.destino?.aeropuertoId);
                return View(ruta);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al preparar el formulario de ruta.");
                TempData["Error"] = "No se pudo abrir el formulario. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Ruta/Create
        [AutorizarPermiso(ModulosSistema.Rutas, AccionesPermiso.Crear)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("origen,destino,tarifaReferencial,activa,frecuencias")] Ruta ruta)
        {
            try
            {
                if (ModelState.IsValid)
                {
                    // Reglas que necesitan la base: aeropuertos existentes y ruta no repetida
                    var origen = await _context.Aeropuertos.Find(AerolineaMongoContext.FiltroId<Aeropuerto>(ruta.origen.aeropuertoId)).FirstOrDefaultAsync();
                    var destino = await _context.Aeropuertos.Find(AerolineaMongoContext.FiltroId<Aeropuerto>(ruta.destino.aeropuertoId)).FirstOrDefaultAsync();
                    if (origen == null || destino == null)
                    {
                        ModelState.AddModelError("", "Seleccione aeropuertos válidos.");
                    }
                    else
                    {
                        // Se copian (embeben) los datos de los aeropuertos
                        ruta.origen = origen.Resumen();
                        ruta.destino = destino.Resumen();
                        if (await _context.Rutas.Find(r => r.origen.aeropuertoId == origen._id && r.destino.aeropuertoId == destino._id).AnyAsync())
                        {
                            ModelState.AddModelError("", "Ya existe una ruta " + ruta.Codigo + ".");
                        }
                    }
                }

                if (ModelState.IsValid)
                {
                    try
                    {
                        ruta._id = ObjectId.GenerateNewId().ToString();
                        ruta.idSql = await _context.SiguienteIdSqlAsync(_context.Rutas);
                        ruta.NumerarFrecuencias(await _context.SiguienteIdSqlAsync(_context.Rutas, "frecuencias"));
                        await _context.Rutas.InsertOneAsync(ruta);
                        return RedirectToAction(nameof(Index));
                    }
                    catch (MongoWriteException ex)
                    {
                        ModelState.AddModelError("", AerolineaMongoContext.MensajeError(ex));
                    }
                }

                var aeropuertos = await _context.Aeropuertos.Find(Builders<Aeropuerto>.Filter.Empty).SortBy(a => a.codigoIATA).ToListAsync();
                ViewData["Origenes"] = new SelectList(aeropuertos, "_id", "Texto", ruta.origen?.aeropuertoId);
                ViewData["Destinos"] = new SelectList(aeropuertos, "_id", "Texto", ruta.destino?.aeropuertoId);
                return View(ruta);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al registrar la ruta.");
                TempData["Error"] = "No se pudo registrar la ruta. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // ======================= EDITAR =======================

        // GET: Ruta/Edit/5
        [AutorizarPermiso(ModulosSistema.Rutas, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> Edit(string id)
        {
            try
            {
                var ruta = await _context.Rutas
                    .Find(AerolineaMongoContext.FiltroId<Ruta>(id))
                    .FirstOrDefaultAsync();
                if (ruta == null)
                {
                    return NotFound();
                }
                var aeropuertos = await _context.Aeropuertos.Find(Builders<Aeropuerto>.Filter.Empty).SortBy(a => a.codigoIATA).ToListAsync();
                ViewData["Origenes"] = new SelectList(aeropuertos, "_id", "Texto", ruta.origen?.aeropuertoId);
                ViewData["Destinos"] = new SelectList(aeropuertos, "_id", "Texto", ruta.destino?.aeropuertoId);
                return View(ruta);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al abrir la ruta para editar.");
                TempData["Error"] = "No se pudo abrir la ruta. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Ruta/Edit/5
        [AutorizarPermiso(ModulosSistema.Rutas, AccionesPermiso.Actualizar)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, [Bind("_id,origen,destino,tarifaReferencial,activa,frecuencias")] Ruta ruta)
        {
            try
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
                    // Reglas que necesitan la base: aeropuertos existentes, ruta no repetida y frecuencias con vuelos
                    var origen = await _context.Aeropuertos.Find(AerolineaMongoContext.FiltroId<Aeropuerto>(ruta.origen.aeropuertoId)).FirstOrDefaultAsync();
                    var destino = await _context.Aeropuertos.Find(AerolineaMongoContext.FiltroId<Aeropuerto>(ruta.destino.aeropuertoId)).FirstOrDefaultAsync();
                    if (origen == null || destino == null)
                    {
                        ModelState.AddModelError("", "Seleccione aeropuertos válidos.");
                    }
                    else
                    {
                        // Se copian (embeben) los datos de los aeropuertos
                        ruta.origen = origen.Resumen();
                        ruta.destino = destino.Resumen();
                        if (await _context.Rutas.Find(r => r.origen.aeropuertoId == origen._id && r.destino.aeropuertoId == destino._id && r._id != ruta._id).AnyAsync())
                        {
                            ModelState.AddModelError("", "Ya existe una ruta " + ruta.Codigo + ".");
                        }
                        var vuelos = await _context.Vuelos.Find(v => v.ruta.rutaId == original._id).ToListAsync();
                        foreach (var error in Ruta.ErroresCambioConVuelos(original, ruta, vuelos))
                        {
                            ModelState.AddModelError("", error);
                        }
                    }
                }

                if (ModelState.IsValid)
                {
                    try
                    {
                        ruta.idSql = original.idSql;
                        ruta.NumerarFrecuencias(await _context.SiguienteIdSqlAsync(_context.Rutas, "frecuencias"));
                        await _context.Rutas.ReplaceOneAsync(AerolineaMongoContext.FiltroId<Ruta>(id), ruta);
                        return RedirectToAction(nameof(Index));
                    }
                    catch (MongoWriteException ex)
                    {
                        ModelState.AddModelError("", AerolineaMongoContext.MensajeError(ex));
                    }
                }

                var aeropuertos = await _context.Aeropuertos.Find(Builders<Aeropuerto>.Filter.Empty).SortBy(a => a.codigoIATA).ToListAsync();
                ViewData["Origenes"] = new SelectList(aeropuertos, "_id", "Texto", ruta.origen?.aeropuertoId);
                ViewData["Destinos"] = new SelectList(aeropuertos, "_id", "Texto", ruta.destino?.aeropuertoId);
                return View(ruta);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al actualizar la ruta.");
                TempData["Error"] = "No se pudo actualizar la ruta. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // ======================= ELIMINAR =======================

        // GET: Ruta/Delete/5
        [AutorizarPermiso(ModulosSistema.Rutas, AccionesPermiso.Eliminar)]
        public async Task<IActionResult> Delete(string id)
        {
            try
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
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al abrir la ruta para eliminar.");
                TempData["Error"] = "No se pudo abrir la ruta. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Ruta/Delete/5
        [AutorizarPermiso(ModulosSistema.Rutas, AccionesPermiso.Eliminar)]
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            try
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

                await _context.Rutas.DeleteOneAsync(AerolineaMongoContext.FiltroId<Ruta>(id));
                return RedirectToAction(nameof(Index));
            }
            catch (MongoException ex)
            {
                // Mensaje sin detalles tecnicos
                _logger.LogError(ex, "Error al eliminar la ruta.");
                TempData["Error"] = "No se pudo eliminar el registro. Intente de nuevo.";
                return RedirectToAction(nameof(Delete), new { id });
            }
        }
    }
}
