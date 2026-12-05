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
    // Un solo documento con los datos de la aerolinea para los comprobantes
    [Authorize]
    public class DatosEmisorController : Controller
    {
        // Contexto de MongoDB (Scoped): un IMongoCollection por coleccion; usa el MongoClient Singleton
        private readonly AerolineaMongoContext _context;
        private readonly ServicioPermisos _permisos;
        private readonly ILogger<DatosEmisorController> _logger;

        public DatosEmisorController(AerolineaMongoContext context, ServicioPermisos permisos, ILogger<DatosEmisorController> logger)
        {
            _context = context;
            _permisos = permisos;
            _logger = logger;
        }

        // ======================= LISTAR Y DETALLE =======================

        // GET: DatosEmisor
        [AutorizarPermiso(ModulosSistema.DatosEmisor, AccionesPermiso.Ver)]
        public async Task<IActionResult> Index()
        {
            try
            {
                var datos = await _context.DatosEmisor.Find(Builders<DatosEmisor>.Filter.Empty).ToListAsync();
                // Es un solo registro: el boton de crear aparece solo si aun no existe
                ViewData["PuedeCrear"] = datos.Count == 0 && await _permisos.TienePermisoAsync(User, ModulosSistema.DatosEmisor, AccionesPermiso.Crear);
                ViewData["PuedeActualizar"] = await _permisos.TienePermisoAsync(User, ModulosSistema.DatosEmisor, AccionesPermiso.Actualizar);
                ViewData["PuedeEliminar"] = await _permisos.TienePermisoAsync(User, ModulosSistema.DatosEmisor, AccionesPermiso.Eliminar);
                return View(datos);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al consultar los datos del emisor.");
                TempData["Error"] = "No se pudieron consultar los datos del emisor. Intente de nuevo.";
                return RedirectToAction("Index", "Home");
            }
        }

        // GET: DatosEmisor/Details/5
        [AutorizarPermiso(ModulosSistema.DatosEmisor, AccionesPermiso.Ver)]
        public async Task<IActionResult> Details(string id)
        {
            try
            {
                var datos = await _context.DatosEmisor
                    .Find(AerolineaMongoContext.FiltroId<DatosEmisor>(id))
                    .FirstOrDefaultAsync();
                if (datos == null)
                {
                    return NotFound();
                }
                ViewData["PuedeActualizar"] = await _permisos.TienePermisoAsync(User, ModulosSistema.DatosEmisor, AccionesPermiso.Actualizar);
                return View(datos);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al consultar los datos del emisor.");
                TempData["Error"] = "No se pudieron consultar los datos del emisor. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // ======================= CREAR =======================

        // GET: DatosEmisor/Create  (solo si aun no existe)
        [AutorizarPermiso(ModulosSistema.DatosEmisor, AccionesPermiso.Crear)]
        public async Task<IActionResult> Create()
        {
            try
            {
                if (await _context.DatosEmisor.Find(Builders<DatosEmisor>.Filter.Empty).AnyAsync())
                {
                    TempData["Error"] = "Los datos del emisor ya existen: edítelos.";
                    return RedirectToAction(nameof(Index));
                }
                return View(new DatosEmisor());
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al preparar el formulario del emisor.");
                TempData["Error"] = "No se pudo abrir el formulario. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: DatosEmisor/Create
        [AutorizarPermiso(ModulosSistema.DatosEmisor, AccionesPermiso.Crear)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("nombreComercial,identificacion,direccion,telefono,correo,leyendaComprobante")] DatosEmisor datos)
        {
            try
            {
                if (await _context.DatosEmisor.Find(Builders<DatosEmisor>.Filter.Empty).AnyAsync())
                {
                    ModelState.AddModelError("", "Los datos del emisor ya existen: edítelos.");
                }

                if (ModelState.IsValid)
                {
                    try
                    {
                        datos._id = ObjectId.GenerateNewId().ToString();
                        datos.idSql = await _context.SiguienteIdSqlAsync(_context.DatosEmisor);
                        datos.Normalizar();
                        await _context.DatosEmisor.InsertOneAsync(datos);
                        return RedirectToAction(nameof(Index));
                    }
                    catch (MongoWriteException ex)
                    {
                        ModelState.AddModelError("", AerolineaMongoContext.MensajeError(ex));
                    }
                }
                return View(datos);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al registrar los datos del emisor.");
                TempData["Error"] = "No se pudieron registrar los datos del emisor. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // ======================= EDITAR =======================

        // GET: DatosEmisor/Edit/5
        [AutorizarPermiso(ModulosSistema.DatosEmisor, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> Edit(string id)
        {
            try
            {
                var datos = await _context.DatosEmisor
                    .Find(AerolineaMongoContext.FiltroId<DatosEmisor>(id))
                    .FirstOrDefaultAsync();
                if (datos == null)
                {
                    return NotFound();
                }
                return View(datos);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al abrir los datos del emisor para editar.");
                TempData["Error"] = "No se pudieron abrir los datos del emisor. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: DatosEmisor/Edit/5
        [AutorizarPermiso(ModulosSistema.DatosEmisor, AccionesPermiso.Actualizar)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, [Bind("_id,nombreComercial,identificacion,direccion,telefono,correo,leyendaComprobante")] DatosEmisor datos)
        {
            try
            {
                var original = await _context.DatosEmisor
                    .Find(AerolineaMongoContext.FiltroId<DatosEmisor>(id))
                    .FirstOrDefaultAsync();
                if (id != datos._id || original == null)
                {
                    return NotFound();
                }

                if (ModelState.IsValid)
                {
                    try
                    {
                        datos.idSql = original.idSql;
                        datos.Normalizar();
                        await _context.DatosEmisor.ReplaceOneAsync(AerolineaMongoContext.FiltroId<DatosEmisor>(id), datos);
                        return RedirectToAction(nameof(Index));
                    }
                    catch (MongoWriteException ex)
                    {
                        ModelState.AddModelError("", AerolineaMongoContext.MensajeError(ex));
                    }
                }
                return View(datos);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al actualizar los datos del emisor.");
                TempData["Error"] = "No se pudieron actualizar los datos del emisor. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // ======================= ELIMINAR =======================

        // GET: DatosEmisor/Delete/5
        [AutorizarPermiso(ModulosSistema.DatosEmisor, AccionesPermiso.Eliminar)]
        public async Task<IActionResult> Delete(string id)
        {
            try
            {
                var datos = await _context.DatosEmisor
                    .Find(AerolineaMongoContext.FiltroId<DatosEmisor>(id))
                    .FirstOrDefaultAsync();
                if (datos == null)
                {
                    return NotFound();
                }
                return View(datos);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al abrir los datos del emisor para eliminar.");
                TempData["Error"] = "No se pudieron abrir los datos del emisor. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: DatosEmisor/Delete/5
        [AutorizarPermiso(ModulosSistema.DatosEmisor, AccionesPermiso.Eliminar)]
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            try
            {
                if (await _context.DatosEmisor.Find(AerolineaMongoContext.FiltroId<DatosEmisor>(id)).FirstOrDefaultAsync() == null)
                {
                    return NotFound();
                }
                await _context.DatosEmisor.DeleteOneAsync(AerolineaMongoContext.FiltroId<DatosEmisor>(id));
                return RedirectToAction(nameof(Index));
            }
            catch (MongoException ex)
            {
                // Mensaje sin detalles tecnicos
                _logger.LogError(ex, "Error al eliminar los datos del emisor.");
                TempData["Error"] = "No se pudo eliminar el registro. Intente de nuevo.";
                return RedirectToAction(nameof(Delete), new { id });
            }
        }
    }
}
