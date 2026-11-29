using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using MoldeMVC_Core.Models;
using System.Diagnostics;

namespace MoldeMVC_Core.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly UserManager<IdentityUser> _userManager;

        public HomeController(ILogger<HomeController> logger, UserManager<IdentityUser> userManager)
        {
            _logger = logger;
            _userManager = userManager;
        }

        public IActionResult Index()
        {
            return View();
        }

        public IActionResult Privacy()
        {
            return View();
        }

        //******************** Acciones publicas para NavBar sin autenticacion ********************
        // Retorna la vista informativa del sistema
        public IActionResult About()
        {
            return View();
        }

        // Retorna la vista de informacion de contacto
        public IActionResult Contact()
        {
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
                if (user == null)
                {
                    ViewBag.Roles = new List<string>();
                    return View();
                }

                ViewBag.Roles = await _userManager.GetRolesAsync(user);
                ViewBag.NombreUsuario = user.UserName;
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
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
