using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MoldeMVC_Core.Models;
using MoldeMVC_Core.Utilitarios.Services;

namespace MoldeMVC_Core.Controllers
{
    //******************** Controlador de Gestion de Permisos por Rol ********************
    // Restringe el acceso al modulo de permisos unicamente al Superusuario.
    // Sin ViewModel: la vista recibe el IdentityRole y la matriz de permisos en ViewData,
    // y el formulario envia la lista de permisos marcados ("Vuelos.Ver", "Vuelos.Crear", ...).
    [Authorize(Roles = RolesSistema.Superusuario)]
    public class PermisoController : Controller
    {
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly ServicioPermisos _servicioPermisos;
        private readonly ILogger<PermisoController> _logger;

        public PermisoController(RoleManager<IdentityRole> roleManager, ServicioPermisos servicioPermisos, ILogger<PermisoController> logger)
        {
            _roleManager = roleManager;
            _servicioPermisos = servicioPermisos;
            _logger = logger;
        }

        // GET: Permiso/Listar  (roles para elegir a cual configurar permisos)
        public async Task<IActionResult> Listar()
        {
            try
            {
                var roles = await _roleManager.Roles.OrderBy(r => r.Name).ToListAsync();
                return View(roles);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al listar los roles.");
                TempData["Error"] = "No se pudieron cargar los roles. Intente de nuevo.";
                return View(new List<IdentityRole>());
            }
        }

        // GET: Permiso/Index?rolId=...  (matriz de permisos ON/OFF desde AspNetRoleClaims)
        public async Task<IActionResult> Index(string rolId)
        {
            if (string.IsNullOrEmpty(rolId))
            {
                return RedirectToAction(nameof(Listar));
            }

            try
            {
                var rol = await _roleManager.FindByIdAsync(rolId);
                if (rol == null) return NotFound();

                // Por modulo: cada accion con su permiso y si el rol ya lo tiene (PermisosSistema)
                ViewData["Matriz"] = ModulosSistema.MatrizPermisos(await _servicioPermisos.ObtenerPermisosRolAsync(rol));
                return View(rol);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al leer los permisos del rol.");
                TempData["Error"] = "No se pudieron cargar los permisos. Intente de nuevo.";
                return RedirectToAction(nameof(Listar));
            }
        }

        // POST: Permiso/Guardar  (guarda los permisos marcados como claims del rol)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Guardar(string rolId, string[] permisos)
        {
            try
            {
                var rol = await _roleManager.FindByIdAsync(rolId);
                if (rol == null) return NotFound();

                // El Superusuario tiene acceso total: sus permisos no se configuran
                if (rol.Name == RolesSistema.Superusuario)
                {
                    TempData["Mensaje"] = "El Superusuario tiene acceso a todos los módulos.";
                    return RedirectToAction(nameof(Listar));
                }

                // Elimina los claims previos para evitar duplicados
                foreach (var claim in ModulosSistema.ClaimsDePermiso(await _roleManager.GetClaimsAsync(rol)))
                {
                    await _roleManager.RemoveClaimAsync(rol, claim);
                }

                // Inserta solo los permisos marcados que existen en el sistema
                foreach (var permiso in ModulosSistema.PermisosElegidos(permisos))
                {
                    await _roleManager.AddClaimAsync(rol, new Claim("Permission", permiso));
                }
                TempData["Mensaje"] = "Permisos del rol " + rol.Name + " guardados.";
                return RedirectToAction(nameof(Listar));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al guardar los permisos del rol.");
                TempData["Error"] = "No se pudieron guardar los permisos. Intente de nuevo.";
                return RedirectToAction(nameof(Index), new { rolId });
            }
        }
    }
    //*************************************************************************************
}
