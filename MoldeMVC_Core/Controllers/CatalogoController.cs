using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using MongoDB.Bson;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;

namespace MoldeMVC_Core.Controllers
{
    [Authorize]
    public class CatalogoController : Controller
    {
        private readonly AerolineaMongoContext _context;

        public CatalogoController(AerolineaMongoContext context)
        {
            _context = context;
        }

        // ======================= LISTAR Y DETALLE =======================

        // GET: Catalogo?tipo=EstadoVuelo
        public async Task<IActionResult> Index(string? tipo)
        {
            var filtro = string.IsNullOrEmpty(tipo) ? Builders<Catalogo>.Filter.Empty : Builders<Catalogo>.Filter.Eq(c => c.tipo, tipo);
            var catalogos = await _context.Catalogos
                .Find(filtro)
                .Sort(Builders<Catalogo>.Sort.Ascending(c => c.tipo).Ascending(c => c.codigo))
                .ToListAsync();

            ViewData["Tipos"] = new SelectList(Catalogo.Tipos, tipo);
            ViewData["Tipo"] = tipo;
            return View(catalogos);
        }

        // GET: Catalogo/Details/5
        public async Task<IActionResult> Details(string id)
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

        // ======================= CREAR =======================

        // GET: Catalogo/Create?tipo=EstadoVuelo
        public IActionResult Create(string? tipo)
        {
            var catalogo = new Catalogo { tipo = tipo ?? "" };
            CargarListas(catalogo);
            return View(catalogo);
        }

        // POST: Catalogo/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("tipo,codigo,descripcion,ocupaInventario,estadoVisual,activo,activa,longitudNumero,longitudCodigoSeguridad,prefijosReferencia,rutaLogo")] Catalogo catalogo)
        {
            if (!ModelState.IsValid)
            {
                CargarListas(catalogo);
                return View(catalogo);
            }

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
                CargarListas(catalogo);
                return View(catalogo);
            }
        }

        // ======================= EDITAR =======================

        // GET: Catalogo/Edit/5
        public async Task<IActionResult> Edit(string id)
        {
            var catalogo = await _context.Catalogos
                .Find(AerolineaMongoContext.FiltroId<Catalogo>(id))
                .FirstOrDefaultAsync();
            if (catalogo == null)
            {
                return NotFound();
            }
            CargarListas(catalogo);
            return View(catalogo);
        }

        // POST: Catalogo/Edit/5  (tipo y codigo no cambian: otros documentos guardan el codigo)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, [Bind("_id,tipo,codigo,descripcion,ocupaInventario,estadoVisual,activo,activa,longitudNumero,longitudCodigoSeguridad,prefijosReferencia,rutaLogo")] Catalogo catalogo)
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
            if (!ModelState.IsValid)
            {
                CargarListas(catalogo);
                return View(catalogo);
            }

            try
            {
                catalogo.Normalizar();
                await _context.Catalogos.ReplaceOneAsync(AerolineaMongoContext.FiltroId<Catalogo>(id), catalogo);
                return RedirectToAction(nameof(Index), new { tipo = catalogo.tipo });
            }
            catch (MongoWriteException ex)
            {
                ModelState.AddModelError("", AerolineaMongoContext.MensajeError(ex));
                CargarListas(catalogo);
                return View(catalogo);
            }
        }

        // ======================= ELIMINAR =======================

        // GET: Catalogo/Delete/5
        public async Task<IActionResult> Delete(string id)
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

        // POST: Catalogo/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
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

        // ======================= METODOS DE APOYO =======================

        private void CargarListas(Catalogo catalogo)
        {
            ViewData["Tipos"] = new SelectList(Catalogo.Tipos, catalogo.tipo);
            ViewData["EstadosVisuales"] = new SelectList(new[] { "DISPONIBLE", "RESERVADO", "OCUPADO" }, catalogo.estadoVisual);
        }
    }
}
