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
    public class PasajeroController : Controller
    {
        // Contexto de MongoDB (Scoped): un IMongoCollection por coleccion; usa el MongoClient Singleton
        private readonly AerolineaMongoContext _context;
        private readonly ServicioPermisos _permisos;
        private readonly ILogger<PasajeroController> _logger;

        public PasajeroController(AerolineaMongoContext context, ServicioPermisos permisos, ILogger<PasajeroController> logger)
        {
            _context = context;
            _permisos = permisos;
            _logger = logger;
        }

        // ======================= LISTAR Y DETALLE =======================

        // GET: Pasajero?buscar=...
        [AutorizarPermiso(ModulosSistema.Pasajeros, AccionesPermiso.Ver)]
        public async Task<IActionResult> Index(string? buscar)
        {
            try
            {
                var filtro = Builders<Pasajero>.Filter.Empty;
                if (!string.IsNullOrWhiteSpace(buscar))
                {
                    var patron = new BsonRegularExpression(System.Text.RegularExpressions.Regex.Escape(buscar.Trim()), "i");
                    filtro = Builders<Pasajero>.Filter.Or(
                        Builders<Pasajero>.Filter.Regex(p => p.nombres, patron),
                        Builders<Pasajero>.Filter.Regex(p => p.apellidos, patron),
                        Builders<Pasajero>.Filter.Regex(p => p.numeroDocumento, patron));
                }

                var pasajeros = await _context.Pasajeros
                    .Find(filtro)
                    .SortBy(p => p.apellidos)
                    .ToListAsync();
                ViewData["Buscar"] = buscar;
                ViewData["PuedeCrear"] = await _permisos.TienePermisoAsync(User, ModulosSistema.Pasajeros, AccionesPermiso.Crear);
                ViewData["PuedeActualizar"] = await _permisos.TienePermisoAsync(User, ModulosSistema.Pasajeros, AccionesPermiso.Actualizar);
                ViewData["PuedeEliminar"] = await _permisos.TienePermisoAsync(User, ModulosSistema.Pasajeros, AccionesPermiso.Eliminar);
                return View(pasajeros);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al listar los pasajeros.");
                TempData["Error"] = "No se pudieron consultar los pasajeros. Intente de nuevo.";
                return RedirectToAction("Index", "Home");
            }
        }

        // GET: Pasajero/Details/5
        [AutorizarPermiso(ModulosSistema.Pasajeros, AccionesPermiso.Ver)]
        public async Task<IActionResult> Details(string id)
        {
            try
            {
                var pasajero = await _context.Pasajeros
                    .Find(AerolineaMongoContext.FiltroId<Pasajero>(id))
                    .FirstOrDefaultAsync();
                if (pasajero == null)
                {
                    return NotFound();
                }

                var asignaciones = await _context.Asignaciones
                    .Find(a => a.pasajeroId == id)
                    .ToListAsync();
                var vuelos = await _context.Vuelos
                    .Find(Builders<Vuelo>.Filter.In(v => v._id, Asignacion.VuelosIdsDe(asignaciones)))
                    .ToListAsync();
                pasajero.CalcularViajes(asignaciones, vuelos);

                ViewData["PuedeActualizar"] = await _permisos.TienePermisoAsync(User, ModulosSistema.Pasajeros, AccionesPermiso.Actualizar);
                return View(pasajero);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al consultar el pasajero.");
                TempData["Error"] = "No se pudo consultar el pasajero. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // ======================= CREAR =======================

        // GET: Pasajero/Create
        [AutorizarPermiso(ModulosSistema.Pasajeros, AccionesPermiso.Crear)]
        public async Task<IActionResult> Create()
        {
            try
            {
                var pasajero = new Pasajero();
                ViewData["TiposDocumento"] = new SelectList(await _context.ObtenerCatalogoAsync("TipoDocumentoIdentidad"), "codigo", "descripcion", pasajero.tipoDocumento?.codigo);
                return View(pasajero);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al preparar el formulario de pasajero.");
                TempData["Error"] = "No se pudo abrir el formulario. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Pasajero/Create
        [AutorizarPermiso(ModulosSistema.Pasajeros, AccionesPermiso.Crear)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("tipoDocumento,numeroDocumento,nombres,apellidos,fechaNacimiento,correo,telefono")] Pasajero pasajero)
        {
            try
            {
                if (ModelState.IsValid)
                {
                    // Copia la descripcion del tipo de documento desde el catalogo (dato embebido)
                    var tipo = await _context.Catalogos
                        .Find(c => c.tipo == "TipoDocumentoIdentidad" && c.codigo == pasajero.tipoDocumento.codigo)
                        .FirstOrDefaultAsync();
                    if (tipo == null)
                    {
                        ModelState.AddModelError("tipoDocumento.codigo", "Seleccione un tipo de documento válido.");
                    }
                    else
                    {
                        pasajero.tipoDocumento.descripcion = tipo.descripcion;
                    }
                }

                if (ModelState.IsValid)
                {
                    try
                    {
                        pasajero._id = ObjectId.GenerateNewId().ToString();
                        pasajero.idSql = await _context.SiguienteIdSqlAsync(_context.Pasajeros);
                        pasajero.fechaRegistro = AerolineaMongoContext.Ahora();
                        pasajero.Normalizar();
                        await _context.Pasajeros.InsertOneAsync(pasajero);
                        return RedirectToAction(nameof(Index));
                    }
                    catch (MongoWriteException ex)
                    {
                        ModelState.AddModelError("", AerolineaMongoContext.MensajeError(ex));
                    }
                }

                ViewData["TiposDocumento"] = new SelectList(await _context.ObtenerCatalogoAsync("TipoDocumentoIdentidad"), "codigo", "descripcion", pasajero.tipoDocumento?.codigo);
                return View(pasajero);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al registrar el pasajero.");
                TempData["Error"] = "No se pudo registrar el pasajero. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // ======================= EDITAR =======================

        // GET: Pasajero/Edit/5
        [AutorizarPermiso(ModulosSistema.Pasajeros, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> Edit(string id)
        {
            try
            {
                var pasajero = await _context.Pasajeros
                    .Find(AerolineaMongoContext.FiltroId<Pasajero>(id))
                    .FirstOrDefaultAsync();
                if (pasajero == null)
                {
                    return NotFound();
                }
                ViewData["TiposDocumento"] = new SelectList(await _context.ObtenerCatalogoAsync("TipoDocumentoIdentidad"), "codigo", "descripcion", pasajero.tipoDocumento?.codigo);
                return View(pasajero);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al abrir el pasajero para editar.");
                TempData["Error"] = "No se pudo abrir el pasajero. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Pasajero/Edit/5
        [AutorizarPermiso(ModulosSistema.Pasajeros, AccionesPermiso.Actualizar)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, [Bind("_id,tipoDocumento,numeroDocumento,nombres,apellidos,fechaNacimiento,correo,telefono")] Pasajero pasajero)
        {
            try
            {
                var original = await _context.Pasajeros
                    .Find(AerolineaMongoContext.FiltroId<Pasajero>(id))
                    .FirstOrDefaultAsync();
                if (id != pasajero._id || original == null)
                {
                    return NotFound();
                }

                if (ModelState.IsValid)
                {
                    // Copia la descripcion del tipo de documento desde el catalogo (dato embebido)
                    var tipo = await _context.Catalogos
                        .Find(c => c.tipo == "TipoDocumentoIdentidad" && c.codigo == pasajero.tipoDocumento.codigo)
                        .FirstOrDefaultAsync();
                    if (tipo == null)
                    {
                        ModelState.AddModelError("tipoDocumento.codigo", "Seleccione un tipo de documento válido.");
                    }
                    else
                    {
                        pasajero.tipoDocumento.descripcion = tipo.descripcion;
                    }
                }

                if (ModelState.IsValid)
                {
                    try
                    {
                        pasajero.idSql = original.idSql;
                        pasajero.fechaRegistro = original.fechaRegistro;
                        pasajero.Normalizar();
                        await _context.Pasajeros.ReplaceOneAsync(AerolineaMongoContext.FiltroId<Pasajero>(id), pasajero);
                        return RedirectToAction(nameof(Index));
                    }
                    catch (MongoWriteException ex)
                    {
                        ModelState.AddModelError("", AerolineaMongoContext.MensajeError(ex));
                    }
                }

                ViewData["TiposDocumento"] = new SelectList(await _context.ObtenerCatalogoAsync("TipoDocumentoIdentidad"), "codigo", "descripcion", pasajero.tipoDocumento?.codigo);
                return View(pasajero);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al actualizar el pasajero.");
                TempData["Error"] = "No se pudo actualizar el pasajero. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // ======================= ELIMINAR =======================

        // GET: Pasajero/Delete/5
        [AutorizarPermiso(ModulosSistema.Pasajeros, AccionesPermiso.Eliminar)]
        public async Task<IActionResult> Delete(string id)
        {
            try
            {
                var pasajero = await _context.Pasajeros
                    .Find(AerolineaMongoContext.FiltroId<Pasajero>(id))
                    .FirstOrDefaultAsync();
                if (pasajero == null)
                {
                    return NotFound();
                }
                return View(pasajero);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al abrir el pasajero para eliminar.");
                TempData["Error"] = "No se pudo abrir el pasajero. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Pasajero/Delete/5
        [AutorizarPermiso(ModulosSistema.Pasajeros, AccionesPermiso.Eliminar)]
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            try
            {
                var pasajero = await _context.Pasajeros
                    .Find(AerolineaMongoContext.FiltroId<Pasajero>(id))
                    .FirstOrDefaultAsync();
                if (pasajero == null)
                {
                    return NotFound();
                }

                if (await _context.Asignaciones.Find(a => a.pasajeroId == id).AnyAsync())
                {
                    ModelState.AddModelError("", "No se puede eliminar: el pasajero tiene vuelos asignados.");
                    return View("Delete", pasajero);
                }

                await _context.Pasajeros.DeleteOneAsync(AerolineaMongoContext.FiltroId<Pasajero>(id));
                return RedirectToAction(nameof(Index));
            }
            catch (MongoException ex)
            {
                // Mensaje sin detalles tecnicos
                _logger.LogError(ex, "Error al eliminar el pasajero.");
                TempData["Error"] = "No se pudo eliminar el registro. Intente de nuevo.";
                return RedirectToAction(nameof(Delete), new { id });
            }
        }
    }
}
