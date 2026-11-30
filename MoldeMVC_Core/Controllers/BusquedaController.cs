using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using MoldeMVC_Core.Utilitarios.Services;

namespace MoldeMVC_Core.Controllers
{
    // Pantallas 5, 6 y 7 de los wireframes: busqueda de vuelos, resultados y disponibilidad.
    // Son PUBLICAS (sin [Authorize]): cualquiera puede consultar vuelos y asientos.
    public class BusquedaController : Controller
    {
        // Contexto de MongoDB (Scoped): un IMongoCollection por coleccion; usa el MongoClient Singleton
        private readonly AerolineaMongoContext _context;
        private readonly ServicioBusqueda _busqueda;
        private readonly ILogger<BusquedaController> _logger;

        public BusquedaController(AerolineaMongoContext context, ServicioBusqueda busqueda, ILogger<BusquedaController> logger)
        {
            _context = context;
            _busqueda = busqueda;
            _logger = logger;
        }

        // ======================= PANTALLA 5: BUSCAR =======================

        // GET: Busqueda?origen=UIO&destino=GYE&fecha=2026-12-15&pasajeros=2
        public async Task<IActionResult> Index(string? origen, string? destino, DateTime? fecha, int pasajeros = 1)
        {
            try
            {
                await _busqueda.CargarFormularioAsync(ViewBag, origen, destino);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al cargar el formulario de busqueda.");
                TempData["Error"] = "No se pudo cargar la búsqueda. Intente de nuevo.";
            }
            ViewData["Fecha"] = fecha?.ToString("yyyy-MM-dd");
            ViewData["Pasajeros"] = pasajeros is >= 1 and <= 7 ? pasajeros : 1;
            return View();
        }

        // GET: Busqueda/Destinos?origen=UIO  (JSON para filtrar el destino con jQuery)
        public async Task<IActionResult> Destinos(string? origen)
        {
            try
            {
                var destinos = Ruta.DestinosDesde(await _busqueda.RutasActivasAsync(), origen);
                return Json(destinos.Select(d => new
                {
                    codigo = d.Destino.codigoIATA,
                    texto = ServicioBusqueda.TextoDestino(d.Destino, d.Escala)
                }));
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al consultar los destinos.");
                return Json(Array.Empty<object>());
            }
        }

        // ======================= PANTALLA 6: RESULTADOS =======================

        // GET: Busqueda/Resultados?origen=UIO&destino=GYE&fecha=2026-12-15&pasajeros=2&horario=Todos
        public async Task<IActionResult> Resultados(string? origen, string? destino, DateTime? fecha, int pasajeros = 1, string horario = "Todos")
        {
            try
            {
                // ---------- Validaciones del servidor (no se confia en el navegador) ----------
                var errores = new List<string>();
                if (string.IsNullOrEmpty(origen)) errores.Add("Seleccione el origen.");
                if (string.IsNullOrEmpty(destino)) errores.Add("Seleccione el destino.");
                if (!string.IsNullOrEmpty(origen) && origen == destino) errores.Add("El destino debe ser distinto del origen.");
                if (fecha == null) errores.Add("Indique la fecha de salida.");
                else if (fecha.Value.Date < DateTime.Today) errores.Add("La fecha de salida no puede ser anterior a hoy.");
                if (pasajeros < 1 || pasajeros > 7) errores.Add("La cantidad de pasajeros debe estar entre 1 y 7.");

                var rutas = await _busqueda.RutasActivasAsync();
                var destinoElegido = Ruta.DestinosDesde(rutas, origen)
                    .FirstOrDefault(d => d.Destino.codigoIATA == destino);
                if (errores.Count == 0 && destinoElegido.Destino == null)
                {
                    errores.Add("No existe una ruta entre el origen y el destino seleccionados.");
                }

                if (errores.Count > 0)
                {
                    // Pantalla 6, punto 17: parametros invalidos -> vuelve a la busqueda con el mensaje
                    TempData["Error"] = string.Join(" ", errores);
                    return RedirectToAction(nameof(Index), new { origen, destino, fecha = fecha?.ToString("yyyy-MM-dd"), pasajeros });
                }

                var dia = fecha!.Value.Date;
                var destinoAeropuerto = destinoElegido.Destino!;
                var origenTexto = rutas.Select(r => r.origen).FirstOrDefault(a => a.codigoIATA == origen)?.localidad ?? origen;

                // Si la ruta no opera ese dia, se informa y no se inventan vuelos
                if (!destinoElegido.Dias.Contains(Vuelo.DiaSemana(dia)))
                {
                    TempData["Info"] = "La ruta " + origenTexto + "–" + destinoAeropuerto.localidad + " opera " +
                        Ruta.DiasTextoDe(destinoElegido.Dias).ToLower() + ". Elija otra fecha.";
                    return RedirectToAction(nameof(Index), new { origen, destino, fecha = dia.ToString("yyyy-MM-dd"), pasajeros });
                }

                // ---------- Vuelos del dia (se excluyen los ya realizados) ----------
                var vuelos = await _context.Vuelos
                    .Find(Builders<Vuelo>.Filter.Eq(v => v.fechaOperacion, AerolineaMongoContext.SoloFecha(dia))
                        & Builders<Vuelo>.Filter.Ne(v => v.estado, "COMPLETADO"))
                    .ToListAsync();

                var ids = vuelos.Select(v => v._id).ToList();
                var asignaciones = await _context.ObtenerAsignacionesQueOcupanAsync(Builders<Asignacion>.Filter.In(a => a.vueloId, ids));
                Vuelo.CalcularOcupacion(vuelos, asignaciones);

                var opciones = Itinerario.ArmarOpciones(vuelos, origen!, destino!, destinoElegido.Escala != null);
                if (horario is "Mañana" or "Tarde" or "Noche")
                {
                    opciones = opciones.Where(o => o.Franja == horario).ToList();
                }

                ViewData["Origen"] = origen;
                ViewData["Destino"] = destino;
                ViewData["Fecha"] = dia.ToString("yyyy-MM-dd");
                ViewData["Pasajeros"] = pasajeros;
                ViewData["Horario"] = horario;
                ViewData["Resumen"] = origenTexto + " → " + destinoAeropuerto.localidad + " · " +
                    Vuelo.NombreDia(Vuelo.DiaSemana(dia)) + " " + dia.ToString("dd/MM/yyyy") + " · " +
                    pasajeros + (pasajeros == 1 ? " pasajero" : " pasajeros");
                ViewBag.Horarios = new SelectList(new[] { "Todos", "Mañana", "Tarde", "Noche" }, horario);
                return View(opciones);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al buscar vuelos.");
                TempData["Error"] = "No se pudo completar la búsqueda. Intente de nuevo.";
                return RedirectToAction(nameof(Index), new { origen, destino, fecha = fecha?.ToString("yyyy-MM-dd"), pasajeros });
            }
        }

        // ======================= PANTALLA 7: DISPONIBILIDAD DE ASIENTOS =======================

        // GET: Busqueda/Disponibilidad/5?pasajeros=2&origen=UIO&destino=GYE
        public async Task<IActionResult> Disponibilidad(string id, int pasajeros = 1, string? origen = null, string? destino = null)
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

                var asignaciones = await _context.ObtenerAsignacionesQueOcupanAsync(Builders<Asignacion>.Filter.Eq(a => a.vueloId, id));
                Aeronave? aeronave = null;
                if (vuelo.aeronave != null)
                {
                    aeronave = await _context.Aeronaves
                        .Find(AerolineaMongoContext.FiltroId<Aeronave>(vuelo.aeronave.aeronaveId))
                        .FirstOrDefaultAsync();
                }
                vuelo.CalcularAsientos(aeronave, asignaciones);

                ViewData["Pasajeros"] = pasajeros is >= 1 and <= 7 ? pasajeros : 1;
                // Para volver a los resultados con la misma busqueda
                ViewData["Origen"] = origen ?? vuelo.ruta.origen.codigoIATA;
                ViewData["Destino"] = destino ?? vuelo.ruta.destino.codigoIATA;
                return View(vuelo);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al consultar la disponibilidad.");
                TempData["Error"] = "No se pudo consultar la disponibilidad. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }
    }
}
