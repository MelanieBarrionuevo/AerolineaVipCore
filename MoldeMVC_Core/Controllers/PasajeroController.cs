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
    public class PasajeroController : Controller
    {
        // Contexto de MongoDB (Scoped): un IMongoCollection por coleccion; usa el MongoClient Singleton
        private readonly AerolineaMongoContext _context;

        public PasajeroController(AerolineaMongoContext context)
        {
            _context = context;
        }

        // ======================= LISTAR Y DETALLE =======================

        // GET: Pasajero?buscar=...  (pantalla 20)
        [AutorizarPermiso(ModulosSistema.Pasajeros, AccionesPermiso.Ver)]
        public async Task<IActionResult> Index(string? buscar)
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
            return View(pasajeros);
        }

        // GET: Pasajero/Details/5
        [AutorizarPermiso(ModulosSistema.Pasajeros, AccionesPermiso.Ver)]
        public async Task<IActionResult> Details(string id)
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
            var idsVuelos = asignaciones.Select(a => a.vueloId).Distinct().ToList();
            var vuelos = await _context.Vuelos
                .Find(Builders<Vuelo>.Filter.In(v => v._id, idsVuelos))
                .ToListAsync();

            pasajero.CalcularViajes(asignaciones, vuelos);

            return View(pasajero);
        }

        // ======================= CREAR =======================

        // GET: Pasajero/Create
        [AutorizarPermiso(ModulosSistema.Pasajeros, AccionesPermiso.Crear)]
        public async Task<IActionResult> Create()
        {
            var pasajero = new Pasajero();
            await CargarListasAsync(pasajero);
            return View(pasajero);
        }

        // POST: Pasajero/Create
        [AutorizarPermiso(ModulosSistema.Pasajeros, AccionesPermiso.Crear)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("tipoDocumento,numeroDocumento,nombres,apellidos,fechaNacimiento,correo,telefono")] Pasajero pasajero)
        {
            if (ModelState.IsValid)
            {
                await CompletarTipoDocumentoAsync(pasajero);
            }
            if (!ModelState.IsValid)
            {
                await CargarListasAsync(pasajero);
                return View(pasajero);
            }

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
                await CargarListasAsync(pasajero);
                return View(pasajero);
            }
        }

        // ======================= EDITAR =======================

        // GET: Pasajero/Edit/5
        [AutorizarPermiso(ModulosSistema.Pasajeros, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> Edit(string id)
        {
            var pasajero = await _context.Pasajeros
                .Find(AerolineaMongoContext.FiltroId<Pasajero>(id))
                .FirstOrDefaultAsync();
            if (pasajero == null)
            {
                return NotFound();
            }
            await CargarListasAsync(pasajero);
            return View(pasajero);
        }

        // POST: Pasajero/Edit/5
        [AutorizarPermiso(ModulosSistema.Pasajeros, AccionesPermiso.Actualizar)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, [Bind("_id,tipoDocumento,numeroDocumento,nombres,apellidos,fechaNacimiento,correo,telefono")] Pasajero pasajero)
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
                await CompletarTipoDocumentoAsync(pasajero);
            }
            if (!ModelState.IsValid)
            {
                await CargarListasAsync(pasajero);
                return View(pasajero);
            }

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
                await CargarListasAsync(pasajero);
                return View(pasajero);
            }
        }

        // ======================= ELIMINAR =======================

        // GET: Pasajero/Delete/5
        [AutorizarPermiso(ModulosSistema.Pasajeros, AccionesPermiso.Eliminar)]
        public async Task<IActionResult> Delete(string id)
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

        // POST: Pasajero/Delete/5
        [AutorizarPermiso(ModulosSistema.Pasajeros, AccionesPermiso.Eliminar)]
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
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

            try
            {
                await _context.Pasajeros.DeleteOneAsync(AerolineaMongoContext.FiltroId<Pasajero>(id));
                return RedirectToAction(nameof(Index));
            }
            catch (MongoException)
            {
                // RT-08: mensaje sin detalles tecnicos
                ModelState.AddModelError("", "No se pudo eliminar el registro. Intente de nuevo.");
                return View("Delete", pasajero);
            }
        }

        // ======================= METODOS DE APOYO =======================

        // Copia la descripcion del tipo de documento desde el catalogo (dato embebido)
        private async Task CompletarTipoDocumentoAsync(Pasajero pasajero)
        {
            var codigo = pasajero.tipoDocumento.codigo;
            var tipo = await _context.Catalogos
                .Find(c => c.tipo == "TipoDocumentoIdentidad" && c.codigo == codigo)
                .FirstOrDefaultAsync();
            if (tipo == null)
            {
                ModelState.AddModelError("tipoDocumento.codigo", "Seleccione un tipo de documento válido.");
                return;
            }
            pasajero.tipoDocumento.descripcion = tipo.descripcion;
        }

        private async Task CargarListasAsync(Pasajero pasajero)
        {
            ViewData["TiposDocumento"] = new SelectList(await _context.ObtenerCatalogoAsync("TipoDocumentoIdentidad"), "codigo", "descripcion", pasajero.tipoDocumento?.codigo);
        }
    }
}
