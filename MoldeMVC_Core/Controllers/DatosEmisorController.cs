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
    // Un solo documento con los datos de la aerolinea para los comprobantes
    [Authorize]
    public class DatosEmisorController : Controller
    {
        // Contexto de MongoDB (Scoped): un IMongoCollection por coleccion; usa el MongoClient Singleton
        private readonly AerolineaMongoContext _context;

        public DatosEmisorController(AerolineaMongoContext context)
        {
            _context = context;
        }

        // ======================= LISTAR Y DETALLE =======================

        // GET: DatosEmisor
        [AutorizarPermiso(ModulosSistema.DatosEmisor, AccionesPermiso.Ver)]
        public async Task<IActionResult> Index()
        {
            return View(await _context.DatosEmisor.Find(Builders<DatosEmisor>.Filter.Empty).ToListAsync());
        }

        // GET: DatosEmisor/Details/5
        [AutorizarPermiso(ModulosSistema.DatosEmisor, AccionesPermiso.Ver)]
        public async Task<IActionResult> Details(string id)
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

        // ======================= CREAR =======================

        // GET: DatosEmisor/Create  (solo si aun no existe)
        [AutorizarPermiso(ModulosSistema.DatosEmisor, AccionesPermiso.Crear)]
        public async Task<IActionResult> Create()
        {
            if (await _context.DatosEmisor.Find(Builders<DatosEmisor>.Filter.Empty).AnyAsync())
            {
                TempData["Error"] = "Los datos del emisor ya existen: edítelos.";
                return RedirectToAction(nameof(Index));
            }
            return View(new DatosEmisor());
        }

        // POST: DatosEmisor/Create
        [AutorizarPermiso(ModulosSistema.DatosEmisor, AccionesPermiso.Crear)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("nombreComercial,identificacion,direccion,telefono,correo,leyendaComprobante")] DatosEmisor datos)
        {
            if (await _context.DatosEmisor.Find(Builders<DatosEmisor>.Filter.Empty).AnyAsync())
            {
                ModelState.AddModelError("", "Los datos del emisor ya existen: edítelos.");
            }
            if (!ModelState.IsValid)
            {
                return View(datos);
            }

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
                return View(datos);
            }
        }

        // ======================= EDITAR =======================

        // GET: DatosEmisor/Edit/5
        [AutorizarPermiso(ModulosSistema.DatosEmisor, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> Edit(string id)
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

        // POST: DatosEmisor/Edit/5
        [AutorizarPermiso(ModulosSistema.DatosEmisor, AccionesPermiso.Actualizar)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, [Bind("_id,nombreComercial,identificacion,direccion,telefono,correo,leyendaComprobante")] DatosEmisor datos)
        {
            var original = await _context.DatosEmisor
                .Find(AerolineaMongoContext.FiltroId<DatosEmisor>(id))
                .FirstOrDefaultAsync();
            if (id != datos._id || original == null)
            {
                return NotFound();
            }
            if (!ModelState.IsValid)
            {
                return View(datos);
            }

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
                return View(datos);
            }
        }

        // ======================= ELIMINAR =======================

        // GET: DatosEmisor/Delete/5
        [AutorizarPermiso(ModulosSistema.DatosEmisor, AccionesPermiso.Eliminar)]
        public async Task<IActionResult> Delete(string id)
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

        // POST: DatosEmisor/Delete/5
        [AutorizarPermiso(ModulosSistema.DatosEmisor, AccionesPermiso.Eliminar)]
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            if (await _context.DatosEmisor.Find(AerolineaMongoContext.FiltroId<DatosEmisor>(id)).FirstOrDefaultAsync() == null)
            {
                return NotFound();
            }
            try
            {
                await _context.DatosEmisor.DeleteOneAsync(AerolineaMongoContext.FiltroId<DatosEmisor>(id));
                return RedirectToAction(nameof(Index));
            }
            catch (MongoException)
            {
                // RT-08: mensaje sin detalles tecnicos
                TempData["Error"] = "No se pudo eliminar el registro. Intente de nuevo.";
                return RedirectToAction(nameof(Delete), new { id });
            }
        }
    }
}
