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
    public class AeronaveController : Controller
    {
        // Contexto de MongoDB (Scoped): un IMongoCollection por coleccion; usa el MongoClient Singleton
        private readonly AerolineaMongoContext _context;
        private readonly ServicioPermisos _permisos;
        private readonly ILogger<AeronaveController> _logger;

        public AeronaveController(AerolineaMongoContext context, ServicioPermisos permisos, ILogger<AeronaveController> logger)
        {
            _context = context;
            _permisos = permisos;
            _logger = logger;
        }

        // ======================= LISTAR Y DETALLE =======================

        // GET: Aeronave
        [AutorizarPermiso(ModulosSistema.Aeronaves, AccionesPermiso.Ver)]
        public async Task<IActionResult> Index()
        {
            try
            {
                var aeronaves = await _context.Aeronaves
                    .Find(Builders<Aeronave>.Filter.Empty)
                    .SortBy(a => a.matricula)
                    .ToListAsync();
                ViewData["PuedeCrear"] = await _permisos.TienePermisoAsync(User, ModulosSistema.Aeronaves, AccionesPermiso.Crear);
                ViewData["PuedeActualizar"] = await _permisos.TienePermisoAsync(User, ModulosSistema.Aeronaves, AccionesPermiso.Actualizar);
                ViewData["PuedeEliminar"] = await _permisos.TienePermisoAsync(User, ModulosSistema.Aeronaves, AccionesPermiso.Eliminar);
                return View(aeronaves);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al listar las aeronaves.");
                TempData["Error"] = "No se pudieron consultar las aeronaves. Intente de nuevo.";
                return RedirectToAction("Index", "Home");
            }
        }

        // GET: Aeronave/Details/5  (revisar asignaciones)
        [AutorizarPermiso(ModulosSistema.Aeronaves, AccionesPermiso.Ver)]
        public async Task<IActionResult> Details(string id)
        {
            try
            {
                var aeronave = await _context.Aeronaves
                    .Find(AerolineaMongoContext.FiltroId<Aeronave>(id))
                    .FirstOrDefaultAsync();
                if (aeronave == null)
                {
                    return NotFound();
                }

                aeronave.Vuelos = await _context.Vuelos
                    .Find(Builders<Vuelo>.Filter.Eq(v => v.aeronave!.aeronaveId, id))
                    .SortByDescending(v => v.fechaOperacion)
                    .ToListAsync();

                ViewData["PuedeActualizar"] = await _permisos.TienePermisoAsync(User, ModulosSistema.Aeronaves, AccionesPermiso.Actualizar);
                return View(aeronave);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al consultar la aeronave.");
                TempData["Error"] = "No se pudo consultar la aeronave. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // ======================= CREAR =======================

        // GET: Aeronave/Create
        [AutorizarPermiso(ModulosSistema.Aeronaves, AccionesPermiso.Crear)]
        public async Task<IActionResult> Create()
        {
            try
            {
                // Flota completa: no se ofrece el formulario
                if (await _context.Aeronaves.CountDocumentsAsync(Builders<Aeronave>.Filter.Empty) >= Aeronave.MaximoFlota)
                {
                    TempData["Error"] = "La flota permite como máximo " + Aeronave.MaximoFlota + " aeronaves. Modifique una existente.";
                    return RedirectToAction(nameof(Index));
                }
                var aeronave = new Aeronave
                {
                    modelo = new ModeloAeronave { fabricante = "Embraer", nombre = "Phenom 300E" },
                    asientos = Aeronave.PlanoPhenom300E()
                };
                ViewData["Estados"] = new SelectList(await _context.ObtenerCatalogoAsync("EstadoAeronave"), "codigo", "descripcion", aeronave.estado);
                return View(aeronave);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al preparar el formulario de aeronave.");
                TempData["Error"] = "No se pudo abrir el formulario. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Aeronave/Create
        [AutorizarPermiso(ModulosSistema.Aeronaves, AccionesPermiso.Crear)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("matricula,estado,modelo,asientos")] Aeronave aeronave)
        {
            try
            {
                // Validacion del servidor: la flota no supera el maximo permitido
                if (await _context.Aeronaves.CountDocumentsAsync(Builders<Aeronave>.Filter.Empty) >= Aeronave.MaximoFlota)
                {
                    ModelState.AddModelError("", "La flota permite como máximo " + Aeronave.MaximoFlota + " aeronaves.");
                }
                if (ModelState.IsValid && !await _context.Catalogos.Find(c => c.tipo == "EstadoAeronave" && c.codigo == aeronave.estado).AnyAsync())
                {
                    ModelState.AddModelError("estado", "Seleccione un estado válido.");
                }

                if (ModelState.IsValid)
                {
                    try
                    {
                        aeronave._id = ObjectId.GenerateNewId().ToString();
                        aeronave.idSql = await _context.SiguienteIdSqlAsync(_context.Aeronaves);
                        aeronave.Normalizar();
                        // El modelo (fabricante + nombre) reutiliza su idSql si ya existe en otra aeronave
                        var mismoModelo = await _context.Aeronaves
                            .Find(a => a.modelo.fabricante == aeronave.modelo.fabricante && a.modelo.nombre == aeronave.modelo.nombre)
                            .FirstOrDefaultAsync();
                        aeronave.modelo.idSql = mismoModelo?.modelo.idSql ?? await _context.SiguienteIdSqlAsync(_context.Aeronaves, null, "modelo.idSql");
                        await _context.Aeronaves.InsertOneAsync(aeronave);
                        return RedirectToAction(nameof(Index));
                    }
                    catch (MongoWriteException ex)
                    {
                        ModelState.AddModelError("", AerolineaMongoContext.MensajeError(ex));
                    }
                }

                ViewData["Estados"] = new SelectList(await _context.ObtenerCatalogoAsync("EstadoAeronave"), "codigo", "descripcion", aeronave.estado);
                return View(aeronave);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al registrar la aeronave.");
                TempData["Error"] = "No se pudo registrar la aeronave. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // ======================= EDITAR =======================

        // GET: Aeronave/Edit/5
        [AutorizarPermiso(ModulosSistema.Aeronaves, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> Edit(string id)
        {
            try
            {
                var aeronave = await _context.Aeronaves
                    .Find(AerolineaMongoContext.FiltroId<Aeronave>(id))
                    .FirstOrDefaultAsync();
                if (aeronave == null)
                {
                    return NotFound();
                }
                ViewData["Estados"] = new SelectList(await _context.ObtenerCatalogoAsync("EstadoAeronave"), "codigo", "descripcion", aeronave.estado);
                return View(aeronave);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al abrir la aeronave para editar.");
                TempData["Error"] = "No se pudo abrir la aeronave. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Aeronave/Edit/5
        [AutorizarPermiso(ModulosSistema.Aeronaves, AccionesPermiso.Actualizar)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, [Bind("_id,matricula,estado,modelo,asientos")] Aeronave aeronave)
        {
            try
            {
                var original = await _context.Aeronaves
                    .Find(AerolineaMongoContext.FiltroId<Aeronave>(id))
                    .FirstOrDefaultAsync();
                if (id != aeronave._id || original == null)
                {
                    return NotFound();
                }

                if (ModelState.IsValid && !await _context.Catalogos.Find(c => c.tipo == "EstadoAeronave" && c.codigo == aeronave.estado).AnyAsync())
                {
                    ModelState.AddModelError("estado", "Seleccione un estado válido.");
                }

                if (ModelState.IsValid)
                {
                    try
                    {
                        aeronave.idSql = original.idSql;
                        aeronave.Normalizar();
                        // El modelo (fabricante + nombre) reutiliza su idSql si ya existe en otra aeronave
                        var mismoModelo = await _context.Aeronaves
                            .Find(a => a.modelo.fabricante == aeronave.modelo.fabricante && a.modelo.nombre == aeronave.modelo.nombre)
                            .FirstOrDefaultAsync();
                        aeronave.modelo.idSql = mismoModelo?.modelo.idSql ?? await _context.SiguienteIdSqlAsync(_context.Aeronaves, null, "modelo.idSql");
                        await _context.Aeronaves.ReplaceOneAsync(AerolineaMongoContext.FiltroId<Aeronave>(id), aeronave);

                        // La aeronave va copiada (embebida) en sus vuelos: se actualizan las copias
                        await _context.Vuelos.UpdateManyAsync(Builders<Vuelo>.Filter.Eq(v => v.aeronave!.aeronaveId, id), Builders<Vuelo>.Update.Set(v => v.aeronave, aeronave.Resumen()));
                        return RedirectToAction(nameof(Index));
                    }
                    catch (MongoWriteException ex)
                    {
                        ModelState.AddModelError("", AerolineaMongoContext.MensajeError(ex));
                    }
                }

                ViewData["Estados"] = new SelectList(await _context.ObtenerCatalogoAsync("EstadoAeronave"), "codigo", "descripcion", aeronave.estado);
                return View(aeronave);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al actualizar la aeronave.");
                TempData["Error"] = "No se pudo actualizar la aeronave. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // ======================= ELIMINAR =======================

        // GET: Aeronave/Delete/5
        [AutorizarPermiso(ModulosSistema.Aeronaves, AccionesPermiso.Eliminar)]
        public async Task<IActionResult> Delete(string id)
        {
            try
            {
                var aeronave = await _context.Aeronaves
                    .Find(AerolineaMongoContext.FiltroId<Aeronave>(id))
                    .FirstOrDefaultAsync();
                if (aeronave == null)
                {
                    return NotFound();
                }
                return View(aeronave);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al abrir la aeronave para eliminar.");
                TempData["Error"] = "No se pudo abrir la aeronave. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Aeronave/Delete/5
        [AutorizarPermiso(ModulosSistema.Aeronaves, AccionesPermiso.Eliminar)]
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            try
            {
                var aeronave = await _context.Aeronaves
                    .Find(AerolineaMongoContext.FiltroId<Aeronave>(id))
                    .FirstOrDefaultAsync();
                if (aeronave == null)
                {
                    return NotFound();
                }

                if (await _context.Vuelos.Find(Builders<Vuelo>.Filter.Eq(v => v.aeronave!.aeronaveId, id)).AnyAsync())
                {
                    ModelState.AddModelError("", "No se puede eliminar: la aeronave tiene vuelos. Puede marcarla como NO_DISPONIBLE.");
                    return View("Delete", aeronave);
                }

                await _context.Aeronaves.DeleteOneAsync(AerolineaMongoContext.FiltroId<Aeronave>(id));
                return RedirectToAction(nameof(Index));
            }
            catch (MongoException ex)
            {
                // Mensaje sin detalles tecnicos
                _logger.LogError(ex, "Error al eliminar la aeronave.");
                TempData["Error"] = "No se pudo eliminar el registro. Intente de nuevo.";
                return RedirectToAction(nameof(Delete), new { id });
            }
        }
    }
}
