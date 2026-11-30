using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using MoldeMVC_Core.Utilitarios.Services;

namespace MoldeMVC_Core.Controllers
{
    // Pantalla 17 (panel de accesos, sin indicadores: el dashboard esta excluido de la primera entrega)
    // y pantalla 21 (consultas y reportes). Solo roles administrativos.
    [Authorize(Roles = RolesSistema.Superusuario + "," + RolesSistema.Administrador)]
    public class AdminController : Controller
    {
        public const int MaximoDiasReporte = 366;

        private readonly AerolineaMongoContext _context;
        private readonly ServicioPermisos _permisos;
        private readonly ILogger<AdminController> _logger;

        public AdminController(AerolineaMongoContext context, ServicioPermisos permisos, ILogger<AdminController> logger)
        {
            _context = context;
            _permisos = permisos;
            _logger = logger;
        }

        // GET: Admin — accesos a las pantallas 18 a 21 segun los permisos del rol
        public async Task<IActionResult> Index()
        {
            var esSuper = User.IsInRole(RolesSistema.Superusuario);
            var permisos = esSuper ? new HashSet<string>() : await _permisos.ObtenerPermisosUsuarioAsync(User);
            ViewData["EsSuper"] = esSuper;
            ViewData["Permisos"] = permisos;
            return View();
        }

        // GET: Admin/Reportes?consulta=ocupacion&desde=2026-11-01&hasta=2026-12-31&rutaId=..&aeronaveId=..&estado=..
        public async Task<IActionResult> Reportes(string? consulta, DateTime? desde, DateTime? hasta, string? rutaId, string? aeronaveId, string? estado)
        {
            var hoy = AerolineaMongoContext.SoloFecha(AerolineaMongoContext.Ahora());
            ViewData["Consulta"] = consulta;
            ViewData["Desde"] = (desde ?? hoy.AddDays(-30)).ToString("yyyy-MM-dd");
            ViewData["Hasta"] = (hasta ?? hoy.AddDays(30)).ToString("yyyy-MM-dd");
            ViewData["Estado"] = estado;
            try
            {
                await CargarFiltrosAsync(rutaId, aeronaveId);
                if (consulta == null)
                {
                    return View(); // primera vez: solo el formulario
                }

                // Validaciones del servidor (las mismas de jQuery)
                if (consulta != "ocupacion" && consulta != "reservas" && consulta != "compras")
                {
                    ModelState.AddModelError("consulta", "Seleccione una consulta.");
                }
                if (desde == null) ModelState.AddModelError("desde", "Ingrese la fecha desde.");
                if (hasta == null) ModelState.AddModelError("hasta", "Ingrese la fecha hasta.");
                if (desde != null && hasta != null && hasta < desde)
                {
                    ModelState.AddModelError("hasta", "«Hasta» no puede ser anterior a «Desde».");
                }
                else if (desde != null && hasta != null && (hasta.Value - desde.Value).TotalDays > MaximoDiasReporte)
                {
                    ModelState.AddModelError("hasta", "El rango no puede superar " + MaximoDiasReporte + " días.");
                }
                if (!string.IsNullOrEmpty(rutaId) && !MongoDB.Bson.ObjectId.TryParse(rutaId, out _))
                {
                    ModelState.AddModelError("rutaId", "Seleccione una ruta de la lista.");
                }
                if (!string.IsNullOrEmpty(aeronaveId) && !MongoDB.Bson.ObjectId.TryParse(aeronaveId, out _))
                {
                    ModelState.AddModelError("aeronaveId", "Seleccione una aeronave de la lista.");
                }
                var estados = await EstadosDeAsync(consulta);
                if (!string.IsNullOrEmpty(estado) && !estados.Contains(estado))
                {
                    ModelState.AddModelError("estado", "Seleccione un estado de la lista.");
                }
                if (!ModelState.IsValid)
                {
                    return View();
                }

                var inicio = AerolineaMongoContext.SoloFecha(desde!.Value);
                var fin = AerolineaMongoContext.SoloFecha(hasta!.Value).AddDays(1); // hasta inclusive
                ViewData["Corte"] = AerolineaMongoContext.Ahora();

                if (consulta == "ocupacion")
                {
                    // Ocupacion por vuelo: Disponibles = Capacidad - Ocupados (asientos que ocupan)
                    var filtro = Builders<Vuelo>.Filter.Gte(v => v.fechaOperacion, inicio) & Builders<Vuelo>.Filter.Lt(v => v.fechaOperacion, fin);
                    if (!string.IsNullOrEmpty(rutaId)) filtro &= Builders<Vuelo>.Filter.Eq(v => v.ruta.rutaId, rutaId);
                    if (!string.IsNullOrEmpty(aeronaveId)) filtro &= Builders<Vuelo>.Filter.Eq(v => v.aeronave!.aeronaveId, aeronaveId);
                    if (!string.IsNullOrEmpty(estado)) filtro &= Builders<Vuelo>.Filter.Eq(v => v.estado, estado);
                    var vuelos = await _context.Vuelos.Find(filtro).SortBy(v => v.fechaOperacion).ThenBy(v => v.frecuencia.horaSalida).ToListAsync();
                    var ocupan = await _context.ObtenerAsignacionesQueOcupanAsync(Builders<Asignacion>.Filter.In(a => a.vueloId, vuelos.Select(v => v._id)));
                    Vuelo.CalcularOcupacion(vuelos, ocupan);
                    ViewData["Vuelos"] = vuelos;
                }
                else if (consulta == "reservas")
                {
                    var filtro = Builders<Reserva>.Filter.Gte(r => r.fechaCreacion, inicio) & Builders<Reserva>.Filter.Lt(r => r.fechaCreacion, fin);
                    if (!string.IsNullOrEmpty(estado)) filtro &= Builders<Reserva>.Filter.Eq(r => r.estado, estado);
                    var reservas = await _context.Reservas.Find(filtro).ToListAsync();
                    var asignaciones = await _context.Asignaciones.Find(Builders<Asignacion>.Filter.In(a => a.reservaId, reservas.Select(r => r._id))).ToListAsync();
                    foreach (var r in reservas)
                    {
                        r.Asignaciones = asignaciones.Where(a => a.reservaId == r._id).ToList();
                    }
                    ViewData["Resumen"] = Reserva.ResumenPorEstado(reservas);
                }
                else
                {
                    // Ventas desde Compra/Pago (pagos simulados)
                    var filtro = Builders<Compra>.Filter.Gte(c => c.fechaCompra, inicio) & Builders<Compra>.Filter.Lt(c => c.fechaCompra, fin);
                    if (!string.IsNullOrEmpty(estado)) filtro &= Builders<Compra>.Filter.Eq(c => c.estado, estado);
                    var compras = await _context.Compras.Find(filtro).SortByDescending(c => c.fechaCompra).ToListAsync();
                    var reservas = await _context.Reservas.Find(Builders<Reserva>.Filter.In(r => r._id, compras.Select(c => c.reservaId))).ToListAsync();
                    foreach (var c in compras)
                    {
                        c.Reserva = reservas.FirstOrDefault(r => r._id == c.reservaId);
                    }
                    ViewData["Compras"] = compras;
                }
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al ejecutar el reporte {Consulta}.", consulta);
                TempData["Error"] = "No se pudo ejecutar la consulta. Intente de nuevo.";
            }
            return View();
        }

        // ======================= METODOS DE APOYO =======================

        private async Task CargarFiltrosAsync(string? rutaId, string? aeronaveId)
        {
            var rutas = await _context.Rutas.Find(Builders<Ruta>.Filter.Empty).ToListAsync();
            var aeronaves = await _context.Aeronaves.Find(Builders<Aeronave>.Filter.Empty).SortBy(a => a.matricula).ToListAsync();
            ViewBag.Rutas = new SelectList(rutas.Select(r => new { r._id, texto = r.origen.codigoIATA + " → " + r.destino.codigoIATA }).OrderBy(r => r.texto), "_id", "texto", rutaId);
            ViewBag.Aeronaves = new SelectList(aeronaves, "_id", "matricula", aeronaveId);
            // Estados de cada consulta (el script de la pagina muestra solo los de la consulta elegida)
            ViewData["EstadosVuelo"] = await EstadosDeAsync("ocupacion");
            ViewData["EstadosReserva"] = await EstadosDeAsync("reservas");
            ViewData["EstadosCompra"] = await EstadosDeAsync("compras");
        }

        private async Task<List<string>> EstadosDeAsync(string? consulta)
        {
            var tipo = consulta switch { "ocupacion" => "EstadoVuelo", "reservas" => "EstadoReserva", "compras" => "EstadoCompra", _ => null };
            return tipo == null ? new List<string>() : (await _context.ObtenerCatalogoAsync(tipo)).Select(c => c.codigo).ToList();
        }
    }
}
