using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using MoldeMVC_Core.Utilitarios.Services;

namespace MoldeMVC_Core.Controllers
{
    // Pantalla 15: check-in de los pasajeros de una reserva pagada.
    // Cliente titular (solo sus reservas) o empleado de counter (permiso Asignaciones.Actualizar).
    [Authorize]
    public class CheckInController : Controller
    {
        private readonly ServicioViaje _viaje;
        private readonly ServicioPermisos _permisos;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly ILogger<CheckInController> _logger;

        public CheckInController(ServicioViaje viaje, ServicioPermisos permisos, UserManager<IdentityUser> userManager, ILogger<CheckInController> logger)
        {
            _viaje = viaje;
            _permisos = permisos;
            _userManager = userManager;
            _logger = logger;
        }

        // GET: CheckIn?codigoReserva=RV00000001&documento=1712345678 (modo=estado: solo consultar)
        public async Task<IActionResult> Index(string? codigoReserva, string? documento, string? modo)
        {
            ViewData["CodigoReserva"] = codigoReserva;
            ViewData["Documento"] = documento;
            ViewData["Modo"] = modo;
            if (codigoReserva == null && documento == null)
            {
                return View((Reserva?)null); // paso 1: localizar la reserva
            }
            if (!ValidarBusqueda(codigoReserva, documento))
            {
                return View((Reserva?)null);
            }
            try
            {
                var reserva = await BuscarAsync(codigoReserva!, documento!);
                if (reserva == null)
                {
                    ViewData["Info"] = "No se encontró una reserva con esos datos.";
                }
                else if (reserva.estado != "CONFIRMADA")
                {
                    ViewData["Error"] = "El check-in solo puede completarse para reservas pagadas.";
                }
                ViewData["Ahora"] = AerolineaMongoContext.Ahora();
                return View(reserva);
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al buscar la reserva para el check-in.");
                ViewData["Error"] = "No se pudo buscar la reserva. Intente de nuevo.";
                return View((Reserva?)null);
            }
        }

        // POST: CheckIn (Confirmar): registra el check-in de los pasajeros marcados
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Index(string? codigoReserva, string? documento, List<string>? asignaciones)
        {
            if (!ValidarBusqueda(codigoReserva, documento))
            {
                ViewData["CodigoReserva"] = codigoReserva;
                ViewData["Documento"] = documento;
                return View((Reserva?)null);
            }
            try
            {
                var reserva = await BuscarAsync(codigoReserva!, documento!);
                if (reserva == null)
                {
                    TempData["Error"] = "No se encontró una reserva con esos datos.";
                }
                else if (asignaciones == null || asignaciones.Count == 0)
                {
                    TempData["Error"] = "Seleccione al menos un pasajero.";
                }
                else
                {
                    var (registrados, errores) = await _viaje.RegistrarCheckInAsync(reserva, asignaciones);
                    if (registrados.Count > 0)
                    {
                        TempData["Mensaje"] = string.Join(" ", registrados.Select(a =>
                            "Check-in completado para " + a.PasajeroTexto + " en " + a.Vuelo?.Codigo + "."));
                    }
                    if (errores.Count > 0)
                    {
                        TempData["Error"] = string.Join(" ", errores);
                    }
                }
            }
            catch (MongoException ex)
            {
                _logger.LogError(ex, "Error al registrar el check-in.");
                TempData["Error"] = "No se pudo registrar el check-in. Intente de nuevo.";
            }
            return RedirectToAction(nameof(Index), new { codigoReserva = codigoReserva!.Trim().ToUpper(), documento = documento!.Trim() });
        }

        // ======================= METODOS DE APOYO =======================

        // Validaciones del servidor del paso 1 (las mismas reglas que jQuery)
        private bool ValidarBusqueda(string? codigoReserva, string? documento)
        {
            if (string.IsNullOrWhiteSpace(codigoReserva) || !Regex.IsMatch(codigoReserva.Trim().ToUpper(), "^RV[0-9]{8}$"))
            {
                ModelState.AddModelError("codigoReserva", "Use el formato RV seguido de 8 dígitos.");
            }
            if (string.IsNullOrWhiteSpace(documento) || documento.Trim().Length < 5 || documento.Trim().Length > 20)
            {
                ModelState.AddModelError("documento", "Ingrese el documento del pasajero (5 a 20 caracteres).");
            }
            return ModelState.IsValid;
        }

        private async Task<Reserva?> BuscarAsync(string codigoReserva, string documento)
        {
            var esCounter = await _permisos.TienePermisoAsync(User, ModulosSistema.Asignaciones, AccionesPermiso.Actualizar);
            return await _viaje.ReservaParaCheckInAsync(codigoReserva, documento, _userManager.GetUserId(User)!, esCounter);
        }
    }
}
