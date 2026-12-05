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
    // Comprobantes ACADEMICOS. El cliente ve los suyos; counter, administrador y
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

                // El cliente ve sus reservas; con Compras.Ver se ven todas
                var verTodas = await _permisos.TienePermisoAsync(User, ModulosSistema.Compras, AccionesPermiso.Ver);
                var usuarioId = _userManager.GetUserId(User)!;
                reservas = await _viaje.ReservasConComprobantesAsync(usuarioId, verTodas);
                ViewData["TieneComprobantes"] = reservas.Count > 0;

                // Vista previa del comprobante elegido (se busca antes de filtrar la lista)
                var seleccion = string.IsNullOrEmpty(ver) ? null : reservas.FirstOrDefault(r => r.CompraDatos!.Comprobante(ver) != null);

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

                if (seleccion != null)
                {
                    // Si el filtro oculto el comprobante elegido, se vuelve a leer completo
                    if (seleccion.CompraDatos!.Comprobante(ver) == null)
                    {
                        seleccion = (await _viaje.ReservasConComprobantesAsync(usuarioId, verTodas)).First(r => r._id == seleccion._id);
                    }
                    var usuario = await _userManager.FindByIdAsync(seleccion.usuarioId);
                    ViewData["Seleccion"] = seleccion;
                    ViewData["Comprobante"] = seleccion.CompraDatos!.Comprobante(ver);
                    ViewData["Emisor"] = await _context.DatosEmisor.Find(Builders<DatosEmisor>.Filter.Empty).FirstOrDefaultAsync();
                    ViewData["Cliente"] = Compra.NombreCliente(usuario, usuario == null ? new List<System.Security.Claims.Claim>() : await _userManager.GetClaimsAsync(usuario));
                    ViewData["EsTitular"] = seleccion.usuarioId == usuarioId;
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
                var verTodas = await _permisos.TienePermisoAsync(User, ModulosSistema.Compras, AccionesPermiso.Ver);
                var reserva = (await _viaje.ReservasConComprobantesAsync(_userManager.GetUserId(User)!, verTodas))
                    .FirstOrDefault(r => r.CompraDatos!.Comprobante(id) != null);
                if (reserva == null)
                {
                    return NotFound();
                }
                var comprobante = reserva.CompraDatos!.Comprobante(id)!;
                var emisor = await _context.DatosEmisor.Find(Builders<DatosEmisor>.Filter.Empty).FirstOrDefaultAsync();
                var usuario = await _userManager.FindByIdAsync(reserva.usuarioId);
                var cliente = Compra.NombreCliente(usuario, usuario == null ? new List<System.Security.Claims.Claim>() : await _userManager.GetClaimsAsync(usuario));
                var archivo = await _pdf.GenerarAsync(reserva, comprobante, emisor, cliente);
                return File(archivo, "application/pdf", comprobante.numero + ".pdf");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al generar el PDF del comprobante {Numero}.", id);
                TempData["Error"] = "No se pudo generar el PDF. Intente de nuevo.";
                return RedirectToAction(nameof(Index), new { ver = id });
            }
        }
    }
}
