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
    public class VueloController : Controller
    {
        // Contexto de MongoDB (Scoped): un IMongoCollection por coleccion; usa el MongoClient Singleton
        private readonly AerolineaMongoContext _context;

        public VueloController(AerolineaMongoContext context)
        {
            _context = context;
        }

        // ======================= LISTAR Y DETALLE =======================

        // GET: Vuelo
        [AutorizarPermiso(ModulosSistema.Vuelos, AccionesPermiso.Ver)]
        public async Task<IActionResult> Index()
        {
            var vuelos = await _context.Vuelos
                .Find(Builders<Vuelo>.Filter.Empty)
                .SortBy(v => v.fechaOperacion)
                .ToListAsync();

            var asignaciones = await _context.ObtenerAsignacionesQueOcupanAsync(Builders<Asignacion>.Filter.Empty);
            Vuelo.CalcularOcupacion(vuelos, asignaciones);

            return View(vuelos);
        }

        // GET: Vuelo/Details/5
        [AutorizarPermiso(ModulosSistema.Vuelos, AccionesPermiso.Ver)]
        public async Task<IActionResult> Details(string id)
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

            return View(vuelo);
        }

        // ======================= CREAR =======================

        // GET: Vuelo/Create
        [AutorizarPermiso(ModulosSistema.Vuelos, AccionesPermiso.Crear)]
        public async Task<IActionResult> Create()
        {
            var vuelo = new Vuelo { fechaOperacion = DateTime.Today };
            await CargarListasAsync(vuelo);
            return View(vuelo);
        }

        // POST: Vuelo/Create
        [AutorizarPermiso(ModulosSistema.Vuelos, AccionesPermiso.Crear)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("fechaOperacion,estado,frecuencia,aeronave")] Vuelo vuelo)
        {
            Vuelo? documento = null;
            if (ModelState.IsValid)
            {
                documento = await ArmarVueloAsync(vuelo, null);
            }

            if (!ModelState.IsValid || documento == null)
            {
                await CargarListasAsync(vuelo);
                return View(vuelo);
            }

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
                await CargarListasAsync(vuelo);
                return View(vuelo);
            }
        }

        // ======================= EDITAR =======================

        // GET: Vuelo/Edit/5
        [AutorizarPermiso(ModulosSistema.Vuelos, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> Edit(string id)
        {
            var vuelo = await _context.Vuelos
                .Find(AerolineaMongoContext.FiltroId<Vuelo>(id))
                .FirstOrDefaultAsync();
            if (vuelo == null)
            {
                return NotFound();
            }

            await CargarListasAsync(vuelo);
            return View(vuelo);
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
                documento = await ArmarVueloAsync(vuelo, original);
            }

            if (!ModelState.IsValid || documento == null)
            {
                await CargarListasAsync(vuelo);
                return View(vuelo);
            }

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
                await CargarListasAsync(vuelo);
                return View(vuelo);
            }
        }

        // ======================= ELIMINAR =======================

        // GET: Vuelo/Delete/5
        [AutorizarPermiso(ModulosSistema.Vuelos, AccionesPermiso.Eliminar)]
        public async Task<IActionResult> Delete(string id)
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

        // POST: Vuelo/Delete/5
        [AutorizarPermiso(ModulosSistema.Vuelos, AccionesPermiso.Eliminar)]
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            var vuelo = await _context.Vuelos
                .Find(AerolineaMongoContext.FiltroId<Vuelo>(id))
                .FirstOrDefaultAsync();
            if (vuelo == null)
            {
                return NotFound();
            }

            // Mongo no tiene claves foraneas: revisamos las referencias a mano
            var tieneAsignaciones = await TieneAsignacionesAsync(id);
            var enItinerario = await _context.Itinerarios
                .Find(Builders<Itinerario>.Filter.ElemMatch(i => i.tramos, t => t.vueloId == id))
                .AnyAsync();

            if (tieneAsignaciones || enItinerario)
            {
                ModelState.AddModelError("", "No se puede eliminar: el vuelo tiene asientos asignados o forma parte de un itinerario.");
                return View("Delete", vuelo);
            }

            try
            {
                await _context.Vuelos.DeleteOneAsync(AerolineaMongoContext.FiltroId<Vuelo>(id));
                return RedirectToAction(nameof(Index));
            }
            catch (MongoException)
            {
                // RT-08: mensaje sin detalles tecnicos
                ModelState.AddModelError("", "No se pudo eliminar el registro. Intente de nuevo.");
                return View("Delete", vuelo);
            }
        }

        // ======================= METODOS DE APOYO =======================

        // Llena las listas desplegables: frecuencias (de rutas), aeronaves y estados (de catalogos)
        private async Task CargarListasAsync(Vuelo vuelo)
        {
            var rutas = await _context.Rutas.Find(Builders<Ruta>.Filter.Empty).ToListAsync();
            var frecuencias = rutas
                .SelectMany(r => r.frecuencias.Select(f => new { r, f }))
                .OrderBy(x => x.f.diaSemana).ThenBy(x => x.f.horaSalida)
                .Select(x => new
                {
                    Id = x.f.idSql,
                    Texto = x.r.origen.codigoIATA + " → " + x.r.destino.codigoIATA + " · " + x.f.DiaTexto
                            + " · " + x.f.HorarioTexto
                            + (x.f.activa && x.r.activa ? "" : " (inactiva)")
                });
            ViewData["Frecuencias"] = new SelectList(frecuencias, "Id", "Texto", vuelo.frecuencia?.idSql);

            var aeronaves = await _context.Aeronaves
                .Find(Builders<Aeronave>.Filter.Empty)
                .SortBy(a => a.matricula)
                .ToListAsync();
            ViewData["Aeronaves"] = new SelectList(
                aeronaves.Select(a => new
                {
                    Id = a._id,
                    Texto = a.Texto + (a.estado == "DISPONIBLE" ? "" : " (no disponible)")
                }),
                "Id", "Texto", vuelo.aeronave?.aeronaveId);

            ViewData["Estados"] = new SelectList(await _context.ObtenerCatalogoAsync("EstadoVuelo"), "codigo", "descripcion", vuelo.estado);
        }

        // Valida las reglas de negocio y arma el documento con los datos EMBEBIDOS
        private async Task<Vuelo?> ArmarVueloAsync(Vuelo form, Vuelo? original)
        {
            // 1. Ruta y frecuencia elegidas (la frecuencia vive embebida dentro de la ruta)
            var frecuenciaIdSql = form.frecuencia.idSql;
            var ruta = await _context.Rutas
                .Find(Builders<Ruta>.Filter.ElemMatch(r => r.frecuencias, f => f.idSql == frecuenciaIdSql))
                .FirstOrDefaultAsync();
            if (ruta == null)
            {
                ModelState.AddModelError("frecuencia.idSql", "Seleccione una frecuencia válida.");
                return null;
            }
            var frecuencia = ruta.frecuencias.First(f => f.idSql == frecuenciaIdSql);

            // 2. Aeronave elegida (opcional)
            Aeronave? aeronave = null;
            if (!string.IsNullOrEmpty(form.aeronave?.aeronaveId))
            {
                aeronave = await _context.Aeronaves
                    .Find(AerolineaMongoContext.FiltroId<Aeronave>(form.aeronave.aeronaveId))
                    .FirstOrDefaultAsync();
                if (aeronave == null)
                {
                    ModelState.AddModelError("aeronave.aeronaveId", "Seleccione una aeronave válida.");
                    return null;
                }
            }

            // 3. Armar el documento: se COPIAN (embeben) los datos de la ruta, la frecuencia y la aeronave
            var documento = new Vuelo
            {
                _id = original?._id ?? ObjectId.GenerateNewId().ToString(),
                idSql = original?.idSql ?? 0, // en Create se asigna antes de insertar
                fechaOperacion = AerolineaMongoContext.SoloFecha(form.fechaOperacion),
                estado = form.estado,
                ruta = new RutaVuelo
                {
                    rutaId = ruta._id,
                    tarifaReferencial = ruta.tarifaReferencial,
                    origen = ruta.origen,
                    destino = ruta.destino
                },
                frecuencia = new FrecuenciaVuelo
                {
                    idSql = frecuencia.idSql,
                    diaSemana = frecuencia.diaSemana,
                    horaSalida = frecuencia.horaSalida,
                    horaLlegada = frecuencia.horaLlegada
                },
                aeronave = aeronave?.Resumen()
            };

            // 4. RT-02: la fecha debe caer en el dia de la frecuencia (logica en Vuelo_Calculos)
            var errorDia = documento.ValidarDiaFrecuencia();
            if (errorDia != null)
            {
                ModelState.AddModelError("fechaOperacion", errorDia);
            }

            // 5. Los vuelos nuevos solo sobre rutas y frecuencias activas
            if (original == null && (!frecuencia.activa || !ruta.activa))
            {
                ModelState.AddModelError("frecuencia.idSql", "La ruta o la frecuencia está inactiva.");
            }

            // 6. El estado debe existir en el catalogo
            if (!await _context.Catalogos.Find(c => c.tipo == "EstadoVuelo" && c.codigo == form.estado).AnyAsync())
            {
                ModelState.AddModelError("estado", "Seleccione un estado válido.");
            }

            // 7. No se repite la misma frecuencia en la misma fecha
            var filtroDuplicado = Builders<Vuelo>.Filter.Eq(v => v.frecuencia.idSql, frecuencia.idSql)
                                & Builders<Vuelo>.Filter.Eq(v => v.fechaOperacion, documento.fechaOperacion)
                                & Builders<Vuelo>.Filter.Ne(v => v._id, documento._id);
            if (await _context.Vuelos.Find(filtroDuplicado).AnyAsync())
            {
                ModelState.AddModelError("fechaOperacion", "Ya existe un vuelo de esta frecuencia en esa fecha.");
            }

            // 8. Aeronave: disponible (RF-020) y sin horarios cruzados ese dia (RT-03)
            if (aeronave != null)
            {
                bool cambiaAeronave = original?.aeronave?.aeronaveId != aeronave._id;
                if (cambiaAeronave && aeronave.estado != "DISPONIBLE")
                {
                    ModelState.AddModelError("aeronave.aeronaveId", "La aeronave seleccionada no está disponible.");
                }

                if (documento.estado != "CANCELADO")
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

            // 9. Un vuelo con asientos asignados no cambia su programacion ni pierde la aeronave
            if (original != null)
            {
                bool cambiaProgramacion = original.frecuencia.idSql != frecuencia.idSql || original.fechaOperacion != documento.fechaOperacion;
                bool quitaAeronave = original.aeronave != null && aeronave == null;

                if ((cambiaProgramacion || quitaAeronave) && await TieneAsignacionesAsync(original._id))
                {
                    ModelState.AddModelError("",
                        "El vuelo tiene asientos asignados: no se puede cambiar su frecuencia o fecha, ni quitarle la aeronave.");
                }
            }

            return ModelState.IsValid ? documento : null;
        }

        private async Task<bool> TieneAsignacionesAsync(string vueloId) =>
            await _context.Asignaciones.Find(a => a.vueloId == vueloId).AnyAsync();
    }
}
