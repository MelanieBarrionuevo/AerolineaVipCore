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
    public class ItinerarioController : Controller
    {
        // Contexto de MongoDB (Scoped): un IMongoCollection por coleccion; usa el MongoClient Singleton
        private readonly AerolineaMongoContext _context;

        public ItinerarioController(AerolineaMongoContext context)
        {
            _context = context;
        }

        // ======================= LISTAR Y DETALLE =======================

        // GET: Itinerario
        [AutorizarPermiso(ModulosSistema.Itinerarios, AccionesPermiso.Ver)]
        public async Task<IActionResult> Index()
        {
            var itinerarios = await _context.Itinerarios
                .Find(Builders<Itinerario>.Filter.Empty)
                .SortBy(i => i.referencia)
                .ToListAsync();
            return View(itinerarios);
        }

        // GET: Itinerario/Details/5  (tramos con los datos de su vuelo)
        [AutorizarPermiso(ModulosSistema.Itinerarios, AccionesPermiso.Ver)]
        public async Task<IActionResult> Details(string id)
        {
            var itinerario = await _context.Itinerarios
                .Find(AerolineaMongoContext.FiltroId<Itinerario>(id))
                .FirstOrDefaultAsync();
            if (itinerario == null)
            {
                return NotFound();
            }

            var idsVuelos = itinerario.tramos.Select(t => t.vueloId).Distinct().ToList();
            var vuelos = await _context.Vuelos
                .Find(Builders<Vuelo>.Filter.In(v => v._id, idsVuelos))
                .ToListAsync();
            itinerario.CalcularTramos(vuelos);

            return View(itinerario);
        }

        // ======================= CREAR =======================

        // GET: Itinerario/Create
        [AutorizarPermiso(ModulosSistema.Itinerarios, AccionesPermiso.Crear)]
        public async Task<IActionResult> Create()
        {
            var itinerario = new Itinerario();
            itinerario.tramos.Add(new TramoItinerario { orden = 1 });
            await CargarListasAsync(itinerario);
            return View(itinerario);
        }

        // POST: Itinerario/Create
        [AutorizarPermiso(ModulosSistema.Itinerarios, AccionesPermiso.Crear)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("referencia,nombre,estado,tramos")] Itinerario itinerario)
        {
            if (ModelState.IsValid)
            {
                await ValidarAsync(itinerario);
            }
            if (!ModelState.IsValid)
            {
                await CargarListasAsync(itinerario);
                return View(itinerario);
            }

            try
            {
                itinerario._id = ObjectId.GenerateNewId().ToString();
                itinerario.idSql = await _context.SiguienteIdSqlAsync(_context.Itinerarios);
                await NumerarTramosAsync(itinerario);
                await _context.Itinerarios.InsertOneAsync(itinerario);
                return RedirectToAction(nameof(Index));
            }
            catch (MongoWriteException ex)
            {
                ModelState.AddModelError("", AerolineaMongoContext.MensajeError(ex));
                await CargarListasAsync(itinerario);
                return View(itinerario);
            }
        }

        // ======================= EDITAR =======================

        // GET: Itinerario/Edit/5
        [AutorizarPermiso(ModulosSistema.Itinerarios, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> Edit(string id)
        {
            var itinerario = await _context.Itinerarios
                .Find(AerolineaMongoContext.FiltroId<Itinerario>(id))
                .FirstOrDefaultAsync();
            if (itinerario == null)
            {
                return NotFound();
            }
            itinerario.tramos = itinerario.tramos.OrderBy(t => t.orden).ToList();
            await CargarListasAsync(itinerario);
            return View(itinerario);
        }

        // POST: Itinerario/Edit/5
        [AutorizarPermiso(ModulosSistema.Itinerarios, AccionesPermiso.Actualizar)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, [Bind("_id,referencia,nombre,estado,tramos")] Itinerario itinerario)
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
                await ValidarAsync(itinerario);
            }
            if (!ModelState.IsValid)
            {
                await CargarListasAsync(itinerario);
                return View(itinerario);
            }

            try
            {
                itinerario.idSql = original.idSql;
                await NumerarTramosAsync(itinerario);
                await _context.Itinerarios.ReplaceOneAsync(AerolineaMongoContext.FiltroId<Itinerario>(id), itinerario);
                return RedirectToAction(nameof(Index));
            }
            catch (MongoWriteException ex)
            {
                ModelState.AddModelError("", AerolineaMongoContext.MensajeError(ex));
                await CargarListasAsync(itinerario);
                return View(itinerario);
            }
        }

        // ======================= ELIMINAR =======================

        // GET: Itinerario/Delete/5
        [AutorizarPermiso(ModulosSistema.Itinerarios, AccionesPermiso.Eliminar)]
        public async Task<IActionResult> Delete(string id)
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

        // POST: Itinerario/Delete/5  (los tramos van embebidos: se eliminan con el itinerario)
        [AutorizarPermiso(ModulosSistema.Itinerarios, AccionesPermiso.Eliminar)]
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            if (await _context.Itinerarios.Find(AerolineaMongoContext.FiltroId<Itinerario>(id)).FirstOrDefaultAsync() == null)
            {
                return NotFound();
            }
            try
            {
                await _context.Itinerarios.DeleteOneAsync(AerolineaMongoContext.FiltroId<Itinerario>(id));
                return RedirectToAction(nameof(Index));
            }
            catch (MongoException)
            {
                // RT-08: mensaje sin detalles tecnicos
                TempData["Error"] = "No se pudo eliminar el registro. Intente de nuevo.";
                return RedirectToAction(nameof(Delete), new { id });
            }
        }

        // ======================= METODOS DE APOYO =======================

        // Reglas que necesitan la base: estado del catalogo y vuelos existentes
        private async Task ValidarAsync(Itinerario itinerario)
        {
            if (!await _context.Catalogos.Find(c => c.tipo == "EstadoItinerario" && c.codigo == itinerario.estado).AnyAsync())
            {
                ModelState.AddModelError("estado", "Seleccione un estado válido.");
            }
            var ids = itinerario.tramos.Select(t => t.vueloId).Where(v => ObjectId.TryParse(v, out _)).Distinct().ToList();
            var existentes = await _context.Vuelos
                .Find(Builders<Vuelo>.Filter.In(v => v._id, ids))
                .ToListAsync();
            if (existentes.Count < itinerario.tramos.Select(t => t.vueloId).Distinct().Count())
            {
                ModelState.AddModelError("", "Seleccione vuelos válidos en todos los tramos.");
            }
        }

        // Los tramos nuevos (idSql = 0) reciben su idSql
        private async Task NumerarTramosAsync(Itinerario itinerario)
        {
            var siguiente = await _context.SiguienteIdSqlAsync(_context.Itinerarios, "tramos");
            foreach (var t in itinerario.tramos.Where(t => t.idSql == 0))
            {
                t.idSql = siguiente++;
            }
            itinerario.Normalizar();
        }

        private async Task CargarListasAsync(Itinerario itinerario)
        {
            var vuelos = await _context.Vuelos
                .Find(Builders<Vuelo>.Filter.Empty)
                .Sort(Builders<Vuelo>.Sort.Descending(v => v.fechaOperacion).Ascending(v => v.frecuencia.horaSalida))
                .ToListAsync();
            ViewData["Vuelos"] = new SelectList(vuelos, "_id", "Texto");
            ViewData["Estados"] = new SelectList(await _context.ObtenerCatalogoAsync("EstadoItinerario"), "codigo", "descripcion", itinerario.estado);
        }
    }
}
