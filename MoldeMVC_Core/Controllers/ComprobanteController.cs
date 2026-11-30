using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using MoldeMVC_Core.Utilitarios.Services;

namespace MoldeMVC_Core.Controllers
{
    // Pantalla 16: comprobantes ACADEMICOS. El cliente ve los suyos; counter, administrador y
    // superusuario (permiso Compras.Ver) ven todos. Vista previa, impresion y descarga en PDF.
    [Authorize]
    public class ComprobanteController : Controller
    {
        private readonly AerolineaMongoContext _context;
        private readonly ServicioViaje _viaje;
        private readonly ServicioPermisos _permisos;
        private readonly ServicioComprobantePdf _pdf;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly ILogger<ComprobanteController> _logger;

        public ComprobanteController(AerolineaMongoContext context, ServicioViaje viaje, ServicioPermisos permisos,
                                     ServicioComprobantePdf pdf, UserManager<IdentityUser> userManager, ILogger<ComprobanteController> logger)
        {
            _context = context;
            _viaje = viaje;
            _permisos = permisos;
            _pdf = pdf;
            _userManager = userManager;
            _logger = logger;
        }

        // GET: Comprobante?desde=2026-11-01&hasta=2026-11-30&tipo=FACTURA&ver=ACAD-000001
        public async Task<IActionResult> Index(DateTime? desde, DateTime? hasta, string? tipo, string? ver)
        {
            ViewData["Desde"] = desde?.ToString("yyyy-MM-dd");
            ViewData["Hasta"] = hasta?.ToString("yyyy-MM-dd");
            ViewData["Tipo"] = tipo;
            ViewBag.Tipos = new SelectList(new[] { "CONFIRMACION", "FACTURA", "NOTA_CREDITO" }
                .Select(t => new { codigo = t, texto = ComprobanteCompra.TipoTextoDe(t) }), "codigo", "texto", tipo);
            var reservas = new List<Reserva>();
            try
            {
                if (desde != null && hasta != null && hasta < desde)
                {
                    ModelState.AddModelError("hasta", "«Hasta» no puede ser anterior a «Desde».");
                }
                reservas = await ReservasPermitidasAsync();
                ViewData["TieneComprobantes"] = reservas.Count > 0;

                // Filtros sobre los comprobantes embebidos (en memoria: no se guarda nada)
                if (ModelState.IsValid)
                {
                    foreach (var r in reservas)
                    {
                        r.CompraDatos!.comprobantes = r.CompraDatos.comprobantes
                            .Where(c => (desde == null || c.fechaEmision.Date >= desde.Value.Date)
                                     && (hasta == null || c.fechaEmision.Date <= hasta.Value.Date)
                                     && (string.IsNullOrEmpty(tipo) || c.tipo == tipo))
                            .OrderByDescending(c => c.fechaEmision).ToList();
                    }
                }
                reservas = reservas.Where(r => r.CompraDatos!.comprobantes.Count > 0)
                    .OrderByDescending(r => r.CompraDatos!.comprobantes.Max(c => c.fechaEmision)).ToList();

                // Vista previa del comprobante elegido
                if (!string.IsNullOrEmpty(ver))
                {
                    var seleccion = reservas.FirstOrDefault(r => r.CompraDatos!.comprobantes.Any(c => c.numero == ver))
                        ?? (await ReservasPermitidasAsync()).FirstOrDefault(r => r.CompraDatos!.comprobantes.Any(c => c.numero == ver));
                    if (seleccion != null)
                    {
                        ViewData["Seleccion"] = seleccion;
                        ViewData["Comprobante"] = seleccion.CompraDatos!.comprobantes.First(c => c.numero == ver);
                        ViewData["Emisor"] = await _context.DatosEmisor.Find(Builders<DatosEmisor>.Filter.Empty).FirstOrDefaultAsync();
                        ViewData["Cliente"] = await NombreClienteAsync(seleccion.usuarioId);
                    }
                }
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al consultar los comprobantes.");
                TempData["Error"] = "No se pudieron cargar los comprobantes. Intente de nuevo.";
            }
            return View(reservas);
        }

        // GET: Comprobante/Pdf/ACAD-000001 (solo con datos guardados y con acceso al comprobante)
        public async Task<IActionResult> Pdf(string id)
        {
            try
            {
                var reserva = (await ReservasPermitidasAsync()).FirstOrDefault(r => r.CompraDatos!.comprobantes.Any(c => c.numero == id));
                if (reserva == null)
                {
                    return NotFound();
                }
                var comprobante = reserva.CompraDatos!.comprobantes.First(c => c.numero == id);
                var emisor = await _context.DatosEmisor.Find(Builders<DatosEmisor>.Filter.Empty).FirstOrDefaultAsync();
                var archivo = await _pdf.GenerarAsync(reserva, comprobante, emisor, await NombreClienteAsync(reserva.usuarioId));
                return File(archivo, "application/pdf", comprobante.numero + ".pdf");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al generar el PDF del comprobante {Numero}.", id);
                TempData["Error"] = "No se pudo generar el PDF. Intente de nuevo.";
                return RedirectToAction(nameof(Index), new { ver = id });
            }
        }

        // ======================= METODOS DE APOYO =======================

        private async Task<List<Reserva>> ReservasPermitidasAsync()
        {
            var verTodas = await _permisos.TienePermisoAsync(User, ModulosSistema.Compras, AccionesPermiso.Ver);
            return await _viaje.ReservasConComprobantesAsync(_userManager.GetUserId(User)!, verTodas);
        }

        // Datos del cliente desde AspNetUsers (nombres y apellidos del registro, o el usuario)
        private async Task<string> NombreClienteAsync(string usuarioId)
        {
            var usuario = await _userManager.FindByIdAsync(usuarioId);
            if (usuario == null)
            {
                return "Usuario de la reserva";
            }
            var claims = await _userManager.GetClaimsAsync(usuario);
            var nombre = (claims.FirstOrDefault(c => c.Type == ClaimTypes.GivenName)?.Value + " " +
                          claims.FirstOrDefault(c => c.Type == ClaimTypes.Surname)?.Value).Trim();
            return (string.IsNullOrEmpty(nombre) ? usuario.UserName : nombre) + " · " + usuario.Email;
        }
    }
}
