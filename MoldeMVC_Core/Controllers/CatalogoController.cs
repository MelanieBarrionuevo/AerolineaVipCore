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
    public class CatalogoController : Controller
    {
        private readonly AerolineaMongoContext _context;
        private readonly ServicioPermisos _permisos;
        private readonly ILogger<CatalogoController> _logger;

        public CatalogoController(AerolineaMongoContext context, ServicioPermisos permisos, ILogger<CatalogoController> logger)
        {
            _context = context;
            _permisos = permisos;
            _logger = logger;
        }

        // ======================= LISTAR Y DETALLE =======================

        // GET: Catalogo?tipo=EstadoVuelo
        [AutorizarPermiso(ModulosSistema.Catalogos, AccionesPermiso.Ver)]
        public async Task<IActionResult> Index(string? tipo)
        {
            try
            {
                var filtro = string.IsNullOrEmpty(tipo) ? Builders<Catalogo>.Filter.Empty : Builders<Catalogo>.Filter.Eq(c => c.tipo, tipo);
                var catalogos = await _context.Catalogos
                    .Find(filtro)
                    .Sort(Builders<Catalogo>.Sort.Ascending(c => c.tipo).Ascending(c => c.codigo))
                    .ToListAsync();

                ViewData["Tipos"] = new SelectList(Catalogo.Tipos, tipo);
                ViewData["Tipo"] = tipo;
                ViewData["PuedeCrear"] = await _permisos.TienePermisoAsync(User, ModulosSistema.Catalogos, AccionesPermiso.Crear);
                ViewData["PuedeActualizar"] = await _permisos.TienePermisoAsync(User, ModulosSistema.Catalogos, AccionesPermiso.Actualizar);
                ViewData["PuedeEliminar"] = await _permisos.TienePermisoAsync(User, ModulosSistema.Catalogos, AccionesPermiso.Eliminar);
                return View(catalogos);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al listar los catalogos.");
                TempData["Error"] = "No se pudieron consultar los catálogos. Intente de nuevo.";
                return RedirectToAction("Index", "Home");
            }
        }

        // GET: Catalogo/Details/5
        [AutorizarPermiso(ModulosSistema.Catalogos, AccionesPermiso.Ver)]
        public async Task<IActionResult> Details(string id)
        {
            try
            {
                var catalogo = await _context.Catalogos
                    .Find(AerolineaMongoContext.FiltroId<Catalogo>(id))
                    .FirstOrDefaultAsync();
                if (catalogo == null)
                {
                    return NotFound();
                }
                ViewData["PuedeActualizar"] = await _permisos.TienePermisoAsync(User, ModulosSistema.Catalogos, AccionesPermiso.Actualizar);
                return View(catalogo);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al consultar el catalogo.");
                TempData["Error"] = "No se pudo consultar el catálogo. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // ======================= CREAR =======================

        // GET: Catalogo/Create?tipo=EstadoVuelo
        [AutorizarPermiso(ModulosSistema.Catalogos, AccionesPermiso.Crear)]
        public async Task<IActionResult> Create(string? tipo)
        {
            // No consulta datos: no hay nada que esperar
            await Task.CompletedTask;
            var catalogo = new Catalogo { tipo = tipo ?? "" };
            ViewData["Tipos"] = new SelectList(Catalogo.Tipos, catalogo.tipo);
            ViewData["EstadosVisuales"] = new SelectList(Catalogo.EstadosVisuales, catalogo.estadoVisual);
            return View(catalogo);
        }

        // POST: Catalogo/Create
        [AutorizarPermiso(ModulosSistema.Catalogos, AccionesPermiso.Crear)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("tipo,codigo,descripcion,ocupaInventario,estadoVisual,activo,activa,longitudNumero,longitudCodigoSeguridad,prefijosReferencia,rutaLogo")] Catalogo catalogo)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    catalogo._id = ObjectId.GenerateNewId().ToString();
                    catalogo.Normalizar();
                    await _context.Catalogos.InsertOneAsync(catalogo);
                    return RedirectToAction(nameof(Index), new { tipo = catalogo.tipo });
                }
                catch (MongoWriteException ex)
                {
                    ModelState.AddModelError("", AerolineaMongoContext.MensajeError(ex));
                }
                catch (MongoException ex)
                {
                    _logger.LogError(ex, "Error al registrar el catalogo.");
                    ModelState.AddModelError("", "No se pudo guardar el registro. Intente de nuevo.");
                }
            }
            ViewData["Tipos"] = new SelectList(Catalogo.Tipos, catalogo.tipo);
            ViewData["EstadosVisuales"] = new SelectList(Catalogo.EstadosVisuales, catalogo.estadoVisual);
            return View(catalogo);
        }

        // ======================= EDITAR =======================

        // GET: Catalogo/Edit/5
        [AutorizarPermiso(ModulosSistema.Catalogos, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> Edit(string id)
        {
            try
            {
                var catalogo = await _context.Catalogos
                    .Find(AerolineaMongoContext.FiltroId<Catalogo>(id))
                    .FirstOrDefaultAsync();
                if (catalogo == null)
                {
                    return NotFound();
                }
                ViewData["Tipos"] = new SelectList(Catalogo.Tipos, catalogo.tipo);
                ViewData["EstadosVisuales"] = new SelectList(Catalogo.EstadosVisuales, catalogo.estadoVisual);
                return View(catalogo);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al abrir el catalogo para editar.");
                TempData["Error"] = "No se pudo abrir el catálogo. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Catalogo/Edit/5  (tipo y codigo no cambian: otros documentos guardan el codigo)
        [AutorizarPermiso(ModulosSistema.Catalogos, AccionesPermiso.Actualizar)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, [Bind("_id,tipo,codigo,descripcion,ocupaInventario,estadoVisual,activo,activa,longitudNumero,longitudCodigoSeguridad,prefijosReferencia,rutaLogo")] Catalogo catalogo)
        {
            try
            {
                var original = await _context.Catalogos
                    .Find(AerolineaMongoContext.FiltroId<Catalogo>(id))
                    .FirstOrDefaultAsync();
                if (id != catalogo._id || original == null)
                {
                    return NotFound();
                }

                catalogo.tipo = original.tipo;
                catalogo.codigo = original.codigo;
                if (ModelState.IsValid)
                {
                    try
                    {
                        catalogo.Normalizar();
                        await _context.Catalogos.ReplaceOneAsync(AerolineaMongoContext.FiltroId<Catalogo>(id), catalogo);
                        return RedirectToAction(nameof(Index), new { tipo = catalogo.tipo });
                    }
                    catch (MongoWriteException ex)
                    {
                        ModelState.AddModelError("", AerolineaMongoContext.MensajeError(ex));
                    }
                }
                ViewData["Tipos"] = new SelectList(Catalogo.Tipos, catalogo.tipo);
                ViewData["EstadosVisuales"] = new SelectList(Catalogo.EstadosVisuales, catalogo.estadoVisual);
                return View(catalogo);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al actualizar el catalogo.");
                TempData["Error"] = "No se pudo actualizar el catálogo. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // ======================= ELIMINAR =======================

        // GET: Catalogo/Delete/5
        [AutorizarPermiso(ModulosSistema.Catalogos, AccionesPermiso.Eliminar)]
        public async Task<IActionResult> Delete(string id)
        {
            try
            {
                var catalogo = await _context.Catalogos
                    .Find(AerolineaMongoContext.FiltroId<Catalogo>(id))
                    .FirstOrDefaultAsync();
                if (catalogo == null)
                {
                    return NotFound();
                }
                return View(catalogo);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al abrir el catalogo para eliminar.");
                TempData["Error"] = "No se pudo abrir el catálogo. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Catalogo/Delete/5
        [AutorizarPermiso(ModulosSistema.Catalogos, AccionesPermiso.Eliminar)]
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            try
            {
                var catalogo = await _context.Catalogos
                    .Find(AerolineaMongoContext.FiltroId<Catalogo>(id))
                    .FirstOrDefaultAsync();
                if (catalogo == null)
                {
                    return NotFound();
                }

                // Integridad: un codigo que usan otros documentos no se elimina
                if (Catalogo.UsosPorTipo.TryGetValue(catalogo.tipo, out var uso))
                {
                    var usos = await _context.ContarUsosAsync(uso.coleccion, uso.campo, catalogo.codigo);
                    if (usos > 0)
                    {
                        ModelState.AddModelError("", "No se puede eliminar: el código " + catalogo.codigo + " está en uso en " + usos + " registro(s).");
                        return View("Delete", catalogo);
                    }
                }

                await _context.Catalogos.DeleteOneAsync(AerolineaMongoContext.FiltroId<Catalogo>(id));
                return RedirectToAction(nameof(Index), new { tipo = catalogo.tipo });
            }
            catch (MongoException ex)
            {
                // Mensaje sin detalles tecnicos
                _logger.LogError(ex, "Error al eliminar el catalogo.");
                TempData["Error"] = "No se pudo eliminar el registro. Intente de nuevo.";
                return RedirectToAction(nameof(Delete), new { id });
            }
        }
    }
}
