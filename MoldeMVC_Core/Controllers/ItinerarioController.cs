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
    public class ItinerarioController : Controller
    {
        // Contexto de MongoDB (Scoped): un IMongoCollection por coleccion; usa el MongoClient Singleton
        private readonly AerolineaMongoContext _context;
        private readonly ServicioPermisos _permisos;
        private readonly ILogger<ItinerarioController> _logger;

        public ItinerarioController(AerolineaMongoContext context, ServicioPermisos permisos, ILogger<ItinerarioController> logger)
        {
            _context = context;
            _permisos = permisos;
            _logger = logger;
        }

        // ======================= LISTAR Y DETALLE =======================

        // GET: Itinerario
        [AutorizarPermiso(ModulosSistema.Itinerarios, AccionesPermiso.Ver)]
        public async Task<IActionResult> Index()
        {
            try
            {
                var itinerarios = await _context.Itinerarios
                    .Find(Builders<Itinerario>.Filter.Empty)
                    .SortBy(i => i.referencia)
                    .ToListAsync();
                ViewData["PuedeCrear"] = await _permisos.TienePermisoAsync(User, ModulosSistema.Itinerarios, AccionesPermiso.Crear);
                ViewData["PuedeActualizar"] = await _permisos.TienePermisoAsync(User, ModulosSistema.Itinerarios, AccionesPermiso.Actualizar);
                ViewData["PuedeEliminar"] = await _permisos.TienePermisoAsync(User, ModulosSistema.Itinerarios, AccionesPermiso.Eliminar);
                return View(itinerarios);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al listar los itinerarios.");
                TempData["Error"] = "No se pudieron consultar los itinerarios. Intente de nuevo.";
                return RedirectToAction("Index", "Home");
            }
        }

        // GET: Itinerario/Details/5  (tramos con los datos de su vuelo)
        [AutorizarPermiso(ModulosSistema.Itinerarios, AccionesPermiso.Ver)]
        public async Task<IActionResult> Details(string id)
        {
            try
            {
                var itinerario = await _context.Itinerarios
                    .Find(AerolineaMongoContext.FiltroId<Itinerario>(id))
                    .FirstOrDefaultAsync();
                if (itinerario == null)
                {
                    return NotFound();
                }

                var vuelos = await _context.Vuelos
                    .Find(Builders<Vuelo>.Filter.In(v => v._id, itinerario.VuelosIds))
                    .ToListAsync();
                itinerario.CalcularTramos(vuelos);

                ViewData["PuedeActualizar"] = await _permisos.TienePermisoAsync(User, ModulosSistema.Itinerarios, AccionesPermiso.Actualizar);
                return View(itinerario);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al consultar el itinerario.");
                TempData["Error"] = "No se pudo consultar el itinerario. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // ======================= CREAR =======================

        // GET: Itinerario/Create
        [AutorizarPermiso(ModulosSistema.Itinerarios, AccionesPermiso.Crear)]
        public async Task<IActionResult> Create()
        {
            try
            {
                var itinerario = new Itinerario();
                itinerario.tramos.Add(new TramoItinerario { orden = 1 });
                var vuelos = await _context.Vuelos
                    .Find(Builders<Vuelo>.Filter.Empty)
                    .Sort(Builders<Vuelo>.Sort.Descending(v => v.fechaOperacion).Ascending(v => v.frecuencia.horaSalida))
                    .ToListAsync();
                ViewData["Vuelos"] = new SelectList(vuelos, "_id", "Texto");
                ViewData["Estados"] = new SelectList(await _context.ObtenerCatalogoAsync("EstadoItinerario"), "codigo", "descripcion", itinerario.estado);
                return View(itinerario);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al preparar el formulario de itinerario.");
                TempData["Error"] = "No se pudo abrir el formulario. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Itinerario/Create
        [AutorizarPermiso(ModulosSistema.Itinerarios, AccionesPermiso.Crear)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("referencia,nombre,estado,tramos")] Itinerario itinerario)
        {
            try
            {
                if (ModelState.IsValid)
                {
                    // Reglas que necesitan la base: estado del catalogo y vuelos existentes
                    if (!await _context.Catalogos.Find(c => c.tipo == "EstadoItinerario" && c.codigo == itinerario.estado).AnyAsync())
                    {
                        ModelState.AddModelError("estado", "Seleccione un estado válido.");
                    }
                    var existentes = await _context.Vuelos
                        .Find(Builders<Vuelo>.Filter.In(v => v._id, itinerario.VuelosIdsValidos))
                        .ToListAsync();
                    if (!itinerario.TodosLosVuelosExisten(existentes))
                    {
                        ModelState.AddModelError("", "Seleccione vuelos válidos en todos los tramos.");
                    }
                }

                if (ModelState.IsValid)
                {
                    try
                    {
                        itinerario._id = ObjectId.GenerateNewId().ToString();
                        itinerario.idSql = await _context.SiguienteIdSqlAsync(_context.Itinerarios);
                        itinerario.NumerarTramos(await _context.SiguienteIdSqlAsync(_context.Itinerarios, "tramos"));
                        await _context.Itinerarios.InsertOneAsync(itinerario);
                        return RedirectToAction(nameof(Index));
                    }
                    catch (MongoWriteException ex)
                    {
                        ModelState.AddModelError("", AerolineaMongoContext.MensajeError(ex));
                    }
                }

                var vuelos = await _context.Vuelos
                    .Find(Builders<Vuelo>.Filter.Empty)
                    .Sort(Builders<Vuelo>.Sort.Descending(v => v.fechaOperacion).Ascending(v => v.frecuencia.horaSalida))
                    .ToListAsync();
                ViewData["Vuelos"] = new SelectList(vuelos, "_id", "Texto");
                ViewData["Estados"] = new SelectList(await _context.ObtenerCatalogoAsync("EstadoItinerario"), "codigo", "descripcion", itinerario.estado);
                return View(itinerario);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al registrar el itinerario.");
                TempData["Error"] = "No se pudo registrar el itinerario. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // ======================= EDITAR =======================

        // GET: Itinerario/Edit/5
        [AutorizarPermiso(ModulosSistema.Itinerarios, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> Edit(string id)
        {
            try
            {
                var itinerario = await _context.Itinerarios
                    .Find(AerolineaMongoContext.FiltroId<Itinerario>(id))
                    .FirstOrDefaultAsync();
                if (itinerario == null)
                {
                    return NotFound();
                }
                itinerario.OrdenarTramos();
                var vuelos = await _context.Vuelos
                    .Find(Builders<Vuelo>.Filter.Empty)
                    .Sort(Builders<Vuelo>.Sort.Descending(v => v.fechaOperacion).Ascending(v => v.frecuencia.horaSalida))
                    .ToListAsync();
                ViewData["Vuelos"] = new SelectList(vuelos, "_id", "Texto");
                ViewData["Estados"] = new SelectList(await _context.ObtenerCatalogoAsync("EstadoItinerario"), "codigo", "descripcion", itinerario.estado);
                return View(itinerario);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al abrir el itinerario para editar.");
                TempData["Error"] = "No se pudo abrir el itinerario. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Itinerario/Edit/5
        [AutorizarPermiso(ModulosSistema.Itinerarios, AccionesPermiso.Actualizar)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, [Bind("_id,referencia,nombre,estado,tramos")] Itinerario itinerario)
        {
            try
            {
                var original = await _context.Itinerarios
                    .Find(AerolineaMongoContext.FiltroId<Itinerario>(id))
                    .FirstOrDefaultAsync();
                if (id != itinerario._id || original == null)
                {
                    return NotFound();
                }

                if (ModelState.IsValid)
                {
                    // Reglas que necesitan la base: estado del catalogo y vuelos existentes
                    if (!await _context.Catalogos.Find(c => c.tipo == "EstadoItinerario" && c.codigo == itinerario.estado).AnyAsync())
                    {
                        ModelState.AddModelError("estado", "Seleccione un estado válido.");
                    }
                    var existentes = await _context.Vuelos
                        .Find(Builders<Vuelo>.Filter.In(v => v._id, itinerario.VuelosIdsValidos))
                        .ToListAsync();
                    if (!itinerario.TodosLosVuelosExisten(existentes))
                    {
                        ModelState.AddModelError("", "Seleccione vuelos válidos en todos los tramos.");
                    }
                }

                if (ModelState.IsValid)
                {
                    try
                    {
                        itinerario.idSql = original.idSql;
                        itinerario.NumerarTramos(await _context.SiguienteIdSqlAsync(_context.Itinerarios, "tramos"));
                        await _context.Itinerarios.ReplaceOneAsync(AerolineaMongoContext.FiltroId<Itinerario>(id), itinerario);
                        return RedirectToAction(nameof(Index));
                    }
                    catch (MongoWriteException ex)
                    {
                        ModelState.AddModelError("", AerolineaMongoContext.MensajeError(ex));
                    }
                }

                var vuelos = await _context.Vuelos
                    .Find(Builders<Vuelo>.Filter.Empty)
                    .Sort(Builders<Vuelo>.Sort.Descending(v => v.fechaOperacion).Ascending(v => v.frecuencia.horaSalida))
                    .ToListAsync();
                ViewData["Vuelos"] = new SelectList(vuelos, "_id", "Texto");
                ViewData["Estados"] = new SelectList(await _context.ObtenerCatalogoAsync("EstadoItinerario"), "codigo", "descripcion", itinerario.estado);
                return View(itinerario);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al actualizar el itinerario.");
                TempData["Error"] = "No se pudo actualizar el itinerario. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // ======================= ELIMINAR =======================

        // GET: Itinerario/Delete/5
        [AutorizarPermiso(ModulosSistema.Itinerarios, AccionesPermiso.Eliminar)]
        public async Task<IActionResult> Delete(string id)
        {
            try
            {
                var itinerario = await _context.Itinerarios
                    .Find(AerolineaMongoContext.FiltroId<Itinerario>(id))
                    .FirstOrDefaultAsync();
                if (itinerario == null)
                {
                    return NotFound();
                }
                return View(itinerario);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al abrir el itinerario para eliminar.");
                TempData["Error"] = "No se pudo abrir el itinerario. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Itinerario/Delete/5  (los tramos van embebidos: se eliminan con el itinerario)
        [AutorizarPermiso(ModulosSistema.Itinerarios, AccionesPermiso.Eliminar)]
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            try
            {
                if (await _context.Itinerarios.Find(AerolineaMongoContext.FiltroId<Itinerario>(id)).FirstOrDefaultAsync() == null)
                {
                    return NotFound();
                }
                await _context.Itinerarios.DeleteOneAsync(AerolineaMongoContext.FiltroId<Itinerario>(id));
                return RedirectToAction(nameof(Index));
            }
            catch (MongoException ex)
            {
                // Mensaje sin detalles tecnicos
                _logger.LogError(ex, "Error al eliminar el itinerario.");
                TempData["Error"] = "No se pudo eliminar el registro. Intente de nuevo.";
                return RedirectToAction(nameof(Delete), new { id });
            }
        }
    }
}
