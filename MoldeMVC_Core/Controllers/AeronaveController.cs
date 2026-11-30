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
    public class AeronaveController : Controller
    {
        // Contexto de MongoDB (Scoped): un IMongoCollection por coleccion; usa el MongoClient Singleton
        private readonly AerolineaMongoContext _context;

        public AeronaveController(AerolineaMongoContext context)
        {
            _context = context;
        }

        // ======================= LISTAR Y DETALLE =======================

        // GET: Aeronave
        [AutorizarPermiso(ModulosSistema.Aeronaves, AccionesPermiso.Ver)]
        public async Task<IActionResult> Index()
        {
            var aeronaves = await _context.Aeronaves
                .Find(Builders<Aeronave>.Filter.Empty)
                .SortBy(a => a.matricula)
                .ToListAsync();
            return View(aeronaves);
        }

        // GET: Aeronave/Details/5  (revisar asignaciones)
        [AutorizarPermiso(ModulosSistema.Aeronaves, AccionesPermiso.Ver)]
        public async Task<IActionResult> Details(string id)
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

            return View(aeronave);
        }

        // ======================= CREAR =======================

        // GET: Aeronave/Create
        [AutorizarPermiso(ModulosSistema.Aeronaves, AccionesPermiso.Crear)]
        public async Task<IActionResult> Create()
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
            await CargarListasAsync(aeronave);
            return View(aeronave);
        }

        // POST: Aeronave/Create
        [AutorizarPermiso(ModulosSistema.Aeronaves, AccionesPermiso.Crear)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("matricula,estado,modelo,asientos")] Aeronave aeronave)
        {
            // Validacion del servidor: la flota no supera el maximo permitido
            if (await _context.Aeronaves.CountDocumentsAsync(Builders<Aeronave>.Filter.Empty) >= Aeronave.MaximoFlota)
            {
                ModelState.AddModelError("", "La flota permite como máximo " + Aeronave.MaximoFlota + " aeronaves.");
            }
            if (ModelState.IsValid)
            {
                await ValidarEstadoAsync(aeronave);
            }
            if (!ModelState.IsValid)
            {
                await CargarListasAsync(aeronave);
                return View(aeronave);
            }

            try
            {
                aeronave._id = ObjectId.GenerateNewId().ToString();
                aeronave.idSql = await _context.SiguienteIdSqlAsync(_context.Aeronaves);
                aeronave.Normalizar();
                await AsignarModeloAsync(aeronave);
                await _context.Aeronaves.InsertOneAsync(aeronave);
                return RedirectToAction(nameof(Index));
            }
            catch (MongoWriteException ex)
            {
                ModelState.AddModelError("", AerolineaMongoContext.MensajeError(ex));
                await CargarListasAsync(aeronave);
                return View(aeronave);
            }
        }

        // ======================= EDITAR =======================

        // GET: Aeronave/Edit/5
        [AutorizarPermiso(ModulosSistema.Aeronaves, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> Edit(string id)
        {
            var aeronave = await _context.Aeronaves
                .Find(AerolineaMongoContext.FiltroId<Aeronave>(id))
                .FirstOrDefaultAsync();
            if (aeronave == null)
            {
                return NotFound();
            }
            await CargarListasAsync(aeronave);
            return View(aeronave);
        }

        // POST: Aeronave/Edit/5
        [AutorizarPermiso(ModulosSistema.Aeronaves, AccionesPermiso.Actualizar)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, [Bind("_id,matricula,estado,modelo,asientos")] Aeronave aeronave)
        {
            var original = await _context.Aeronaves
                .Find(AerolineaMongoContext.FiltroId<Aeronave>(id))
                .FirstOrDefaultAsync();
            if (id != aeronave._id || original == null)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                await ValidarEstadoAsync(aeronave);
            }
            if (!ModelState.IsValid)
            {
                await CargarListasAsync(aeronave);
                return View(aeronave);
            }

            try
            {
                aeronave.idSql = original.idSql;
                aeronave.Normalizar();
                await AsignarModeloAsync(aeronave);
                await _context.Aeronaves.ReplaceOneAsync(AerolineaMongoContext.FiltroId<Aeronave>(id), aeronave);

                // La aeronave va copiada (embebida) en sus vuelos: se actualizan las copias
                await _context.Vuelos.UpdateManyAsync(Builders<Vuelo>.Filter.Eq(v => v.aeronave!.aeronaveId, id), Builders<Vuelo>.Update.Set(v => v.aeronave, aeronave.Resumen()));

                return RedirectToAction(nameof(Index));
            }
            catch (MongoWriteException ex)
            {
                ModelState.AddModelError("", AerolineaMongoContext.MensajeError(ex));
                await CargarListasAsync(aeronave);
                return View(aeronave);
            }
        }

        // ======================= ELIMINAR =======================

        // GET: Aeronave/Delete/5
        [AutorizarPermiso(ModulosSistema.Aeronaves, AccionesPermiso.Eliminar)]
        public async Task<IActionResult> Delete(string id)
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

        // POST: Aeronave/Delete/5
        [AutorizarPermiso(ModulosSistema.Aeronaves, AccionesPermiso.Eliminar)]
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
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

            try
            {
                await _context.Aeronaves.DeleteOneAsync(AerolineaMongoContext.FiltroId<Aeronave>(id));
                return RedirectToAction(nameof(Index));
            }
            catch (MongoException)
            {
                // Mensaje sin detalles tecnicos
                ModelState.AddModelError("", "No se pudo eliminar el registro. Intente de nuevo.");
                return View("Delete", aeronave);
            }
        }

        // ======================= METODOS DE APOYO =======================

        private async Task ValidarEstadoAsync(Aeronave aeronave)
        {
            if (!await _context.Catalogos.Find(c => c.tipo == "EstadoAeronave" && c.codigo == aeronave.estado).AnyAsync())
            {
                ModelState.AddModelError("estado", "Seleccione un estado válido.");
            }
        }

        // El modelo (fabricante + nombre) reutiliza su idSql si ya existe en otra aeronave
        private async Task AsignarModeloAsync(Aeronave aeronave)
        {
            var fabricante = aeronave.modelo.fabricante;
            var nombre = aeronave.modelo.nombre;
            var mismoModelo = await _context.Aeronaves
                .Find(a => a.modelo.fabricante == fabricante && a.modelo.nombre == nombre)
                .FirstOrDefaultAsync();
            aeronave.modelo.idSql = mismoModelo?.modelo.idSql ?? await _context.SiguienteIdSqlAsync(_context.Aeronaves, null, "modelo.idSql");
        }

        private async Task CargarListasAsync(Aeronave aeronave)
        {
            ViewData["Estados"] = new SelectList(await _context.ObtenerCatalogoAsync("EstadoAeronave"), "codigo", "descripcion", aeronave.estado);
        }
    }
}
