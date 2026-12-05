using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using MoldeMVC_Core.Utilitarios.Services;

namespace MoldeMVC_Core.Controllers
{
    // Check-in de los pasajeros de una reserva pagada.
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
            ViewData["SoloEstado"] = modo == "estado";
            ViewData["Ahora"] = AerolineaMongoContext.Ahora();
            if (codigoReserva == null && documento == null)
            {
                return View((Reserva?)null); // paso 1: localizar la reserva
            }

            // Validaciones del servidor del paso 1 (reglas en Reserva_Calculos)
            foreach (var error in Reserva.ValidarBusquedaCheckIn(codigoReserva, documento))
            {
                ModelState.AddModelError(error.Key, error.Value);
            }
            if (!ModelState.IsValid)
            {
                return View((Reserva?)null);
            }

            try
            {
                // El counter (Asignaciones.Actualizar) busca cualquier reserva; el cliente solo las suyas
                var esCounter = await _permisos.TienePermisoAsync(User, ModulosSistema.Asignaciones, AccionesPermiso.Actualizar);
                var reserva = await _viaje.ReservaParaCheckInAsync(codigoReserva!, documento!, _userManager.GetUserId(User)!, esCounter);
                if (reserva == null)
                {
                    ViewData["Info"] = "No se encontró una reserva con esos datos.";
                }
                else if (reserva.estado != "CONFIRMADA")
                {
                    ViewData["Error"] = "El check-in solo puede completarse para reservas pagadas.";
                }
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
            foreach (var error in Reserva.ValidarBusquedaCheckIn(codigoReserva, documento))
            {
                ModelState.AddModelError(error.Key, error.Value);
            }
            if (!ModelState.IsValid)
            {
                ViewData["CodigoReserva"] = codigoReserva;
                ViewData["Documento"] = documento;
                ViewData["SoloEstado"] = false;
                ViewData["Ahora"] = AerolineaMongoContext.Ahora();
                return View((Reserva?)null);
            }

            try
            {
                var esCounter = await _permisos.TienePermisoAsync(User, ModulosSistema.Asignaciones, AccionesPermiso.Actualizar);
                var reserva = await _viaje.ReservaParaCheckInAsync(codigoReserva!, documento!, _userManager.GetUserId(User)!, esCounter);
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
                        TempData["Mensaje"] = Asignacion.MensajeCheckIn(registrados);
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
    }
}
