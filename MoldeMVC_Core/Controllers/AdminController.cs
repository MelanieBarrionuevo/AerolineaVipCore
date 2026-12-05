using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using MoldeMVC_Core.Utilitarios.Services;

namespace MoldeMVC_Core.Controllers
{
    // Panel de accesos, dashboard de indicadores (MOD-12) y consultas y reportes.
    // Solo roles administrativos.
    [Authorize(Roles = RolesSistema.Superusuario + "," + RolesSistema.Administrador)]
    public class AdminController : Controller
    {
        private readonly AerolineaMongoContext _context;
        private readonly ServicioPermisos _permisos;
        private readonly ILogger<AdminController> _logger;

        public AdminController(AerolineaMongoContext context, ServicioPermisos permisos, ILogger<AdminController> logger)
        {
            _context = context;
            _permisos = permisos;
            _logger = logger;
        }

        // GET: Admin — accesos a los modulos administrativos segun los permisos del rol
        public async Task<IActionResult> Index()
        {
            try
            {
                var esSuper = User.IsInRole(RolesSistema.Superusuario);
                var permisos = esSuper ? new HashSet<string>() : await _permisos.ObtenerPermisosUsuarioAsync(User);
                return View(ModulosSistema.AccesosAdministracion(esSuper, permisos));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar los accesos de administracion.");
                TempData["Error"] = "No se pudieron cargar los accesos. Intente de nuevo.";
                return RedirectToAction("Index", "Home");
            }
        }

        // GET: Admin/Dashboard — indicadores operacionales con los datos actuales de MongoDB (MOD-12)
        public async Task<IActionResult> Dashboard()
        {
            var ahora = AerolineaMongoContext.Ahora();
            var hoy = AerolineaMongoContext.SoloFecha(ahora);
            ViewData["Corte"] = ahora.ToString("dd/MM/yyyy HH:mm");
            ViewData["Dias"] = Vuelo.DiasDashboard;
            try
            {
                // 1. Ocupacion de los vuelos de los proximos dias (sin los cancelados)
                var filtroVuelos = Builders<Vuelo>.Filter.Gte(v => v.fechaOperacion, hoy)
                    & Builders<Vuelo>.Filter.Lt(v => v.fechaOperacion, hoy.AddDays(Vuelo.DiasDashboard))
                    & Builders<Vuelo>.Filter.Ne(v => v.estado, "CANCELADO");
                var vuelos = await _context.Vuelos.Find(filtroVuelos).SortBy(v => v.fechaOperacion).ThenBy(v => v.frecuencia.horaSalida).ToListAsync();
                var ocupan = await _context.ObtenerAsignacionesQueOcupanAsync(Builders<Asignacion>.Filter.In(a => a.vueloId, vuelos.Select(v => v._id)));
                Vuelo.CalcularOcupacion(vuelos, ocupan);
                ViewData["Vuelos"] = vuelos;
                ViewData["OcupacionTotal"] = Vuelo.OcupacionTotal(vuelos);

                // 2. Reservas activas: pendientes que aun no vencen y confirmadas
                var filtroPendientes = Builders<Reserva>.Filter.Eq(r => r.estado, "PENDIENTE")
                    & Builders<Reserva>.Filter.Gt(r => r.fechaExpiracion, ahora);
                ViewData["ReservasPendientes"] = await _context.Reservas.CountDocumentsAsync(filtroPendientes);
                ViewData["ReservasConfirmadas"] = await _context.Reservas.CountDocumentsAsync(Builders<Reserva>.Filter.Eq(r => r.estado, "CONFIRMADA"));

                // 3. Compras recientes y total pagado en los ultimos 30 dias
                var recientes = await _context.Compras.Find(Builders<Compra>.Filter.Empty).SortByDescending(c => c.fechaCompra).Limit(5).ToListAsync();
                var reservas = await _context.Reservas.Find(Builders<Reserva>.Filter.In(r => r._id, recientes.Select(c => c.reservaId))).ToListAsync();
                foreach (var c in recientes)
                {
                    c.Reserva = reservas.FirstOrDefault(r => r._id == c.reservaId);
                }
                ViewData["Compras"] = recientes;
                var ultimoMes = await _context.Compras.Find(Builders<Compra>.Filter.Gte(c => c.fechaCompra, hoy.AddDays(-30))).ToListAsync();
                ViewData["TotalPagado"] = Catalogo.Dinero(Compra.TotalPagado(ultimoMes));

                // 4. Estado de la flota
                var aeronaves = await _context.Aeronaves.Find(Builders<Aeronave>.Filter.Empty).SortBy(a => a.matricula).ToListAsync();
                ViewData["Aeronaves"] = aeronaves;
                ViewData["AeronavesDisponibles"] = Aeronave.ContarDisponibles(aeronaves);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al cargar el dashboard.");
                TempData["Error"] = "No se pudieron cargar los indicadores. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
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
                // Listas de los filtros
                var rutas = await _context.Rutas.Find(Builders<Ruta>.Filter.Empty).ToListAsync();
                var aeronaves = await _context.Aeronaves.Find(Builders<Aeronave>.Filter.Empty).SortBy(a => a.matricula).ToListAsync();
                ViewBag.Rutas = new SelectList(rutas.OrderBy(r => r.FlechaTexto), "_id", "FlechaTexto", rutaId);
                ViewBag.Aeronaves = new SelectList(aeronaves, "_id", "matricula", aeronaveId);
                // Estados de cada consulta (el script de la pagina muestra solo los de la consulta elegida)
                var estadosPorConsulta = new Dictionary<string, List<string>>
                {
                    ["ocupacion"] = (await _context.ObtenerCatalogoAsync("EstadoVuelo")).Select(c => c.codigo).ToList(),
                    ["reservas"] = (await _context.ObtenerCatalogoAsync("EstadoReserva")).Select(c => c.codigo).ToList(),
                    ["compras"] = (await _context.ObtenerCatalogoAsync("EstadoCompra")).Select(c => c.codigo).ToList()
                };
                ViewData["EstadosPorConsulta"] = estadosPorConsulta;
                if (consulta == null)
                {
                    return View(); // primera vez: solo el formulario
                }

                // Validaciones del servidor (reglas en Catalogo_Calculos)
                var errores = Catalogo.ValidarReporte(consulta, desde, hasta, rutaId, aeronaveId, estado,
                    estadosPorConsulta.GetValueOrDefault(consulta) ?? new List<string>());
                foreach (var error in errores)
                {
                    ModelState.AddModelError(error.Key, error.Value);
                }
                if (!ModelState.IsValid)
                {
                    return View();
                }

                var inicio = AerolineaMongoContext.SoloFecha(desde!.Value);
                var fin = AerolineaMongoContext.SoloFecha(hasta!.Value).AddDays(1); // hasta inclusive
                ViewData["Corte"] = AerolineaMongoContext.Ahora().ToString("dd/MM/yyyy HH:mm");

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
                    var resumen = Reserva.ResumenPorEstado(reservas);
                    ViewData["Resumen"] = resumen;
                    var totales = Reserva.TotalesResumen(resumen);
                    ViewData["TotalReservas"] = totales.Reservas;
                    ViewData["TotalAsientos"] = totales.Asientos;
                    ViewData["TotalImporte"] = Catalogo.Dinero(totales.Importe);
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
                    ViewData["TotalPagado"] = Catalogo.Dinero(Compra.TotalPagado(compras));
                }
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al ejecutar el reporte {Consulta}.", consulta);
                TempData["Error"] = "No se pudo ejecutar la consulta. Intente de nuevo.";
            }
            return View();
        }
    }
}
