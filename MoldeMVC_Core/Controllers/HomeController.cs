using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using MoldeMVC_Core.Models;
using MoldeMVC_Core.Utilitarios.Services;
using System.Diagnostics;

namespace MoldeMVC_Core.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly ServicioBusqueda _busqueda;

        public HomeController(ILogger<HomeController> logger, UserManager<IdentityUser> userManager, ServicioBusqueda busqueda)
        {
            _logger = logger;
            _userManager = userManager;
            _busqueda = busqueda;
        }

        //******************** Pagina de inicio ********************
        // Publica: presenta la aerolinea, el formulario «Encuentra tu vuelo» y los destinos con sus dias
        public async Task<IActionResult> Index()
        {
            try
            {
                await _busqueda.CargarFormularioAsync(ViewBag, ServicioBusqueda.OrigenInicial, null);
            }
            catch (Exception ex)
            {
                // La pagina de inicio se muestra aunque no haya conexion con MongoDB
                _logger.LogError(ex, "Error al cargar los destinos de la pagina de inicio.");
                ViewBag.Origenes = new SelectList(Array.Empty<string>());
                ViewBag.Destinos = new SelectList(Array.Empty<string>());
                TempData["Error"] = "Por ahora no se pueden consultar los vuelos. Intente más tarde.";
            }
            // Datos de la seccion de destinos y del formulario
            ViewData["DesdeTexto"] = Aeropuerto.DesdeTexto(ViewBag.OrigenElegido as Aeropuerto);
            ViewData["OrigenCodigo"] = (ViewBag.OrigenElegido as Aeropuerto)?.codigoIATA;
            ViewData["SinDestinos"] = !(ViewBag.Destinos is SelectList destinos && destinos.Any());
            ViewData["Pasajeros"] = 1;
            return View();
        }
        //*************************************************************************************

        public async Task<IActionResult> Privacy()
        {
            // No consulta datos: no hay nada que esperar
            await Task.CompletedTask;
            return View();
        }

        //******************** Acciones publicas para NavBar sin autenticacion ********************
        // Retorna la vista informativa del sistema
        public async Task<IActionResult> About()
        {
            // No consulta datos: no hay nada que esperar
            await Task.CompletedTask;
            return View();
        }

        // Retorna la vista de informacion de contacto
        public async Task<IActionResult> Contact()
        {
            // No consulta datos: no hay nada que esperar
            await Task.CompletedTask;
            return View();
        }
        //****************************************************************************************

        //******************** Conocer rol del usuario actual ********************
        public async Task<IActionResult> VerRoles()
        {
            if (User.Identity?.IsAuthenticated != true)
            {
                return RedirectToAction("Index");
            }

            try
            {
                var user = await _userManager.GetUserAsync(User);
                ViewBag.NombreUsuario = user?.UserName ?? User.Identity?.Name ?? "";
                if (user == null)
                {
                    ViewBag.Roles = new List<string>();
                    return View();
                }

                ViewBag.Roles = await _userManager.GetRolesAsync(user);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al consultar los roles del usuario.");
                ViewBag.Roles = new List<string>();
                TempData["Error"] = "No se pudieron consultar sus roles. Intente de nuevo.";
            }
            return View();
        }
        //************************************************************************

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public async Task<IActionResult> Error()
        {
            // No consulta datos: no hay nada que esperar
            await Task.CompletedTask;
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
