using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Utilitarios.Filters;
using MoldeMVC_Core.Utilitarios.Services;
using MoldeMVC_Core.Models;

namespace MoldeMVC_Core.Controllers
{
    [Authorize]
    public class VueloController : Controller
    {
        // Contexto de MongoDB (Scoped): un IMongoCollection por coleccion; usa el MongoClient Singleton
        private readonly AerolineaMongoContext _context;
        private readonly ServicioPermisos _permisos;
        private readonly ILogger<VueloController> _logger;

        public VueloController(AerolineaMongoContext context, ServicioPermisos permisos, ILogger<VueloController> logger)
        {
            _context = context;
            _permisos = permisos;
            _logger = logger;
        }

        // ======================= LISTAR Y DETALLE =======================

        // GET: Vuelo
        [AutorizarPermiso(ModulosSistema.Vuelos, AccionesPermiso.Ver)]
        public async Task<IActionResult> Index()
        {
            try
            {
                var vuelos = await _context.Vuelos
                    .Find(Builders<Vuelo>.Filter.Empty)
                    .SortBy(v => v.fechaOperacion)
                    .ToListAsync();

                var asignaciones = await _context.ObtenerAsignacionesQueOcupanAsync(Builders<Asignacion>.Filter.Empty);
                Vuelo.CalcularOcupacion(vuelos, asignaciones);

                ViewData["PuedeCrear"] = await _permisos.TienePermisoAsync(User, ModulosSistema.Vuelos, AccionesPermiso.Crear);
                ViewData["PuedeActualizar"] = await _permisos.TienePermisoAsync(User, ModulosSistema.Vuelos, AccionesPermiso.Actualizar);
                ViewData["PuedeEliminar"] = await _permisos.TienePermisoAsync(User, ModulosSistema.Vuelos, AccionesPermiso.Eliminar);
                return View(vuelos);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al listar los vuelos.");
                TempData["Error"] = "No se pudieron consultar los vuelos. Intente de nuevo.";
                return RedirectToAction("Index", "Home");
            }
        }

        // GET: Vuelo/Details/5
        [AutorizarPermiso(ModulosSistema.Vuelos, AccionesPermiso.Ver)]
        public async Task<IActionResult> Details(string id)
        {
            try
            {
                var vuelo = await _context.Vuelos
                    .Find(AerolineaMongoContext.FiltroId<Vuelo>(id))
                    .FirstOrDefaultAsync();
                if (vuelo == null)
                {
                    return NotFound();
                }

                var asignaciones = await _context.ObtenerAsignacionesQueOcupanAsync(
                    Builders<Asignacion>.Filter.Eq(a => a.vueloId, id));

                Aeronave? aeronave = null;
                if (vuelo.aeronave != null)
                {
                    aeronave = await _context.Aeronaves
                        .Find(AerolineaMongoContext.FiltroId<Aeronave>(vuelo.aeronave.aeronaveId))
                        .FirstOrDefaultAsync();
                }

                vuelo.CalcularAsientos(aeronave, asignaciones);

                ViewData["PuedeActualizar"] = await _permisos.TienePermisoAsync(User, ModulosSistema.Vuelos, AccionesPermiso.Actualizar);
                return View(vuelo);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al consultar el vuelo.");
                TempData["Error"] = "No se pudo consultar el vuelo. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // ======================= CREAR =======================

        // GET: Vuelo/Create
        [AutorizarPermiso(ModulosSistema.Vuelos, AccionesPermiso.Crear)]
        public async Task<IActionResult> Create()
        {
            try
            {
                var vuelo = new Vuelo { fechaOperacion = DateTime.Today };
                // Listas desplegables: frecuencias (de rutas), aeronaves y estados (de catalogos)
                ViewData["Frecuencias"] = Vuelo.OpcionesFrecuencias(await _context.Rutas.Find(Builders<Ruta>.Filter.Empty).ToListAsync(), vuelo.frecuencia?.idSql);
                ViewData["Aeronaves"] = Vuelo.OpcionesAeronaves(await _context.Aeronaves.Find(Builders<Aeronave>.Filter.Empty).SortBy(a => a.matricula).ToListAsync(), vuelo.aeronave?.aeronaveId);
                ViewData["Estados"] = new SelectList(await _context.ObtenerCatalogoAsync("EstadoVuelo"), "codigo", "descripcion", vuelo.estado);
                return View(vuelo);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al preparar el formulario de vuelo.");
                TempData["Error"] = "No se pudo abrir el formulario. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Vuelo/Create
        [AutorizarPermiso(ModulosSistema.Vuelos, AccionesPermiso.Crear)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("fechaOperacion,estado,frecuencia,aeronave")] Vuelo vuelo)
        {
            try
            {
                Vuelo? documento = null;
                if (ModelState.IsValid)
                {
                    // 1. Ruta y frecuencia elegidas (la frecuencia vive embebida dentro de la ruta)
                    var ruta = await _context.Rutas
                        .Find(Builders<Ruta>.Filter.ElemMatch(r => r.frecuencias, f => f.idSql == vuelo.frecuencia.idSql))
                        .FirstOrDefaultAsync();

                    // 2. Aeronave elegida (opcional)
                    Aeronave? aeronave = null;
                    if (!string.IsNullOrEmpty(vuelo.aeronave?.aeronaveId))
                    {
                        aeronave = await _context.Aeronaves
                            .Find(AerolineaMongoContext.FiltroId<Aeronave>(vuelo.aeronave.aeronaveId))
                            .FirstOrDefaultAsync();
                    }

                    if (ruta == null)
                    {
                        ModelState.AddModelError("frecuencia.idSql", "Seleccione una frecuencia válida.");
                    }
                    else if (!string.IsNullOrEmpty(vuelo.aeronave?.aeronaveId) && aeronave == null)
                    {
                        ModelState.AddModelError("aeronave.aeronaveId", "Seleccione una aeronave válida.");
                    }
                    else
                    {
                        // 3. Documento con los datos embebidos y reglas sin base (Vuelo_Calculos)
                        documento = Vuelo.Armar(vuelo, null, ruta, aeronave);
                        foreach (var error in documento.ErroresProgramacion(null, ruta, aeronave, false))
                        {
                            ModelState.AddModelError(error.Campo, error.Mensaje);
                        }

                        // 4. El estado debe existir en el catalogo
                        if (!await _context.Catalogos.Find(c => c.tipo == "EstadoVuelo" && c.codigo == vuelo.estado).AnyAsync())
                        {
                            ModelState.AddModelError("estado", "Seleccione un estado válido.");
                        }

                        // 5. No se repite la misma frecuencia en la misma fecha
                        var filtroDuplicado = Builders<Vuelo>.Filter.Eq(v => v.frecuencia.idSql, documento.frecuencia.idSql)
                                            & Builders<Vuelo>.Filter.Eq(v => v.fechaOperacion, documento.fechaOperacion)
                                            & Builders<Vuelo>.Filter.Ne(v => v._id, documento._id);
                        if (await _context.Vuelos.Find(filtroDuplicado).AnyAsync())
                        {
                            ModelState.AddModelError("fechaOperacion", "Ya existe un vuelo de esta frecuencia en esa fecha.");
                        }

                        // 6. La aeronave no tiene horarios cruzados ese dia
                        if (aeronave != null && documento.estado != "CANCELADO")
                        {
                            var mismoDia = await _context.Vuelos.Find(Builders<Vuelo>.Filter.Eq(v => v.aeronave!.aeronaveId, aeronave._id)
                                & Builders<Vuelo>.Filter.Eq(v => v.fechaOperacion, documento.fechaOperacion)).ToListAsync();
                            var cruce = documento.BuscarCruce(mismoDia);
                            if (cruce != null)
                            {
                                ModelState.AddModelError("aeronave.aeronaveId",
                                    $"La aeronave {aeronave.matricula} ya tiene el vuelo {cruce.RutaTexto} de {cruce.HorarioTexto} ese día.");
                            }
                        }
                    }
                }

                if (ModelState.IsValid && documento != null)
                {
                    try
                    {
                        // idSql es obligatorio en el $jsonSchema y unico por indice: siguiente = maximo + 1
                        documento.idSql = await _context.SiguienteIdSqlAsync(_context.Vuelos);
                        await _context.Vuelos.InsertOneAsync(documento);
                        return RedirectToAction(nameof(Index));
                    }
                    catch (MongoWriteException ex)
                    {
                        ModelState.AddModelError("", AerolineaMongoContext.MensajeError(ex));
                    }
                }

                ViewData["Frecuencias"] = Vuelo.OpcionesFrecuencias(await _context.Rutas.Find(Builders<Ruta>.Filter.Empty).ToListAsync(), vuelo.frecuencia?.idSql);
                ViewData["Aeronaves"] = Vuelo.OpcionesAeronaves(await _context.Aeronaves.Find(Builders<Aeronave>.Filter.Empty).SortBy(a => a.matricula).ToListAsync(), vuelo.aeronave?.aeronaveId);
                ViewData["Estados"] = new SelectList(await _context.ObtenerCatalogoAsync("EstadoVuelo"), "codigo", "descripcion", vuelo.estado);
                return View(vuelo);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al programar el vuelo.");
                TempData["Error"] = "No se pudo programar el vuelo. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // ======================= EDITAR =======================

        // GET: Vuelo/Edit/5
        [AutorizarPermiso(ModulosSistema.Vuelos, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> Edit(string id)
        {
            try
            {
                var vuelo = await _context.Vuelos
                    .Find(AerolineaMongoContext.FiltroId<Vuelo>(id))
                    .FirstOrDefaultAsync();
                if (vuelo == null)
                {
                    return NotFound();
                }

                ViewData["Frecuencias"] = Vuelo.OpcionesFrecuencias(await _context.Rutas.Find(Builders<Ruta>.Filter.Empty).ToListAsync(), vuelo.frecuencia?.idSql);
                ViewData["Aeronaves"] = Vuelo.OpcionesAeronaves(await _context.Aeronaves.Find(Builders<Aeronave>.Filter.Empty).SortBy(a => a.matricula).ToListAsync(), vuelo.aeronave?.aeronaveId);
                ViewData["Estados"] = new SelectList(await _context.ObtenerCatalogoAsync("EstadoVuelo"), "codigo", "descripcion", vuelo.estado);
                return View(vuelo);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al abrir el vuelo para editar.");
                TempData["Error"] = "No se pudo abrir el vuelo. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Vuelo/Edit/5
        [AutorizarPermiso(ModulosSistema.Vuelos, AccionesPermiso.Actualizar)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, [Bind("_id,fechaOperacion,estado,frecuencia,aeronave")] Vuelo vuelo)
        {
            if (id != vuelo._id)
            {
                return NotFound();
            }

            try
            {
                var original = await _context.Vuelos
                    .Find(AerolineaMongoContext.FiltroId<Vuelo>(id))
                    .FirstOrDefaultAsync();
                if (original == null)
                {
                    return NotFound();
                }

                Vuelo? documento = null;
                if (ModelState.IsValid)
                {
                    // 1. Ruta y frecuencia elegidas (la frecuencia vive embebida dentro de la ruta)
                    var ruta = await _context.Rutas
                        .Find(Builders<Ruta>.Filter.ElemMatch(r => r.frecuencias, f => f.idSql == vuelo.frecuencia.idSql))
                        .FirstOrDefaultAsync();

                    // 2. Aeronave elegida (opcional)
                    Aeronave? aeronave = null;
                    if (!string.IsNullOrEmpty(vuelo.aeronave?.aeronaveId))
                    {
                        aeronave = await _context.Aeronaves
                            .Find(AerolineaMongoContext.FiltroId<Aeronave>(vuelo.aeronave.aeronaveId))
                            .FirstOrDefaultAsync();
                    }

                    if (ruta == null)
                    {
                        ModelState.AddModelError("frecuencia.idSql", "Seleccione una frecuencia válida.");
                    }
                    else if (!string.IsNullOrEmpty(vuelo.aeronave?.aeronaveId) && aeronave == null)
                    {
                        ModelState.AddModelError("aeronave.aeronaveId", "Seleccione una aeronave válida.");
                    }
                    else
                    {
                        // 3. Documento con los datos embebidos y reglas sin base (Vuelo_Calculos)
                        var tieneAsignaciones = await _context.Asignaciones.Find(a => a.vueloId == original._id).AnyAsync();
                        documento = Vuelo.Armar(vuelo, original, ruta, aeronave);
                        foreach (var error in documento.ErroresProgramacion(original, ruta, aeronave, tieneAsignaciones))
                        {
                            ModelState.AddModelError(error.Campo, error.Mensaje);
                        }

                        // 4. El estado debe existir en el catalogo
                        if (!await _context.Catalogos.Find(c => c.tipo == "EstadoVuelo" && c.codigo == vuelo.estado).AnyAsync())
                        {
                            ModelState.AddModelError("estado", "Seleccione un estado válido.");
                        }

                        // 5. No se repite la misma frecuencia en la misma fecha
                        var filtroDuplicado = Builders<Vuelo>.Filter.Eq(v => v.frecuencia.idSql, documento.frecuencia.idSql)
                                            & Builders<Vuelo>.Filter.Eq(v => v.fechaOperacion, documento.fechaOperacion)
                                            & Builders<Vuelo>.Filter.Ne(v => v._id, documento._id);
                        if (await _context.Vuelos.Find(filtroDuplicado).AnyAsync())
                        {
                            ModelState.AddModelError("fechaOperacion", "Ya existe un vuelo de esta frecuencia en esa fecha.");
                        }

                        // 6. La aeronave no tiene horarios cruzados ese dia
                        if (aeronave != null && documento.estado != "CANCELADO")
                        {
                            var mismoDia = await _context.Vuelos.Find(Builders<Vuelo>.Filter.Eq(v => v.aeronave!.aeronaveId, aeronave._id)
                                & Builders<Vuelo>.Filter.Eq(v => v.fechaOperacion, documento.fechaOperacion)).ToListAsync();
                            var cruce = documento.BuscarCruce(mismoDia);
                            if (cruce != null)
                            {
                                ModelState.AddModelError("aeronave.aeronaveId",
                                    $"La aeronave {aeronave.matricula} ya tiene el vuelo {cruce.RutaTexto} de {cruce.HorarioTexto} ese día.");
                            }
                        }
                    }
                }

                if (ModelState.IsValid && documento != null)
                {
                    try
                    {
                        if ((await _context.Vuelos.ReplaceOneAsync(AerolineaMongoContext.FiltroId<Vuelo>(id), documento)).MatchedCount == 0)
                        {
                            return NotFound();
                        }
                        return RedirectToAction(nameof(Index));
                    }
                    catch (MongoWriteException ex)
                    {
                        ModelState.AddModelError("", AerolineaMongoContext.MensajeError(ex));
                    }
                }

                ViewData["Frecuencias"] = Vuelo.OpcionesFrecuencias(await _context.Rutas.Find(Builders<Ruta>.Filter.Empty).ToListAsync(), vuelo.frecuencia?.idSql);
                ViewData["Aeronaves"] = Vuelo.OpcionesAeronaves(await _context.Aeronaves.Find(Builders<Aeronave>.Filter.Empty).SortBy(a => a.matricula).ToListAsync(), vuelo.aeronave?.aeronaveId);
                ViewData["Estados"] = new SelectList(await _context.ObtenerCatalogoAsync("EstadoVuelo"), "codigo", "descripcion", vuelo.estado);
                return View(vuelo);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al actualizar el vuelo.");
                TempData["Error"] = "No se pudo actualizar el vuelo. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // ======================= ELIMINAR =======================

        // GET: Vuelo/Delete/5
        [AutorizarPermiso(ModulosSistema.Vuelos, AccionesPermiso.Eliminar)]
        public async Task<IActionResult> Delete(string id)
        {
            try
            {
                var vuelo = await _context.Vuelos
                    .Find(AerolineaMongoContext.FiltroId<Vuelo>(id))
                    .FirstOrDefaultAsync();
                if (vuelo == null)
                {
                    return NotFound();
                }
                return View(vuelo);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al abrir el vuelo para eliminar.");
                TempData["Error"] = "No se pudo abrir el vuelo. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Vuelo/Delete/5
        [AutorizarPermiso(ModulosSistema.Vuelos, AccionesPermiso.Eliminar)]
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            try
            {
                var vuelo = await _context.Vuelos
                    .Find(AerolineaMongoContext.FiltroId<Vuelo>(id))
                    .FirstOrDefaultAsync();
                if (vuelo == null)
                {
                    return NotFound();
                }

                // Mongo no tiene claves foraneas: revisamos las referencias a mano
                var tieneAsignaciones = await _context.Asignaciones.Find(a => a.vueloId == id).AnyAsync();
                var enItinerario = await _context.Itinerarios
                    .Find(Builders<Itinerario>.Filter.ElemMatch(i => i.tramos, t => t.vueloId == id))
                    .AnyAsync();

                if (tieneAsignaciones || enItinerario)
                {
                    ModelState.AddModelError("", "No se puede eliminar: el vuelo tiene asientos asignados o forma parte de un itinerario.");
                    return View("Delete", vuelo);
                }

                await _context.Vuelos.DeleteOneAsync(AerolineaMongoContext.FiltroId<Vuelo>(id));
                return RedirectToAction(nameof(Index));
            }
            catch (MongoException ex)
            {
                // Mensaje sin detalles tecnicos
                _logger.LogError(ex, "Error al eliminar el vuelo.");
                TempData["Error"] = "No se pudo eliminar el registro. Intente de nuevo.";
                return RedirectToAction(nameof(Delete), new { id });
            }
        }
    }
}
