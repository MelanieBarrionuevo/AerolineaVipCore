using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MoldeMVC_Core.Models;

namespace MoldeMVC_Core.Controllers
{
    //******************** Controlador de Gestion de Roles (AspNetRoles) ********************
    // Acceso restringido exclusivamente al Superusuario
    [Authorize(Roles = RolesSistema.Superusuario)]
    public class RolController : Controller
    {
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly ILogger<RolController> _logger;

        public RolController(RoleManager<IdentityRole> roleManager, ILogger<RolController> logger)
        {
            _roleManager = roleManager;
            _logger = logger;
        }

        // ======================= LISTAR =======================

        // GET: Rol
        public async Task<IActionResult> Index()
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

        // ======================= CREAR =======================

        // GET: Rol/Create
        public async Task<IActionResult> Create()
        {
            // No consulta datos: no hay nada que esperar
            await Task.CompletedTask;
            return View();
        }

        // POST: Rol/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(string roleName)
        {
            if (string.IsNullOrWhiteSpace(roleName))
            {
                ModelState.AddModelError("", "El nombre del rol es obligatorio.");
                return View();
            }

            try
            {
                if (await _roleManager.RoleExistsAsync(roleName.Trim()))
                {
                    ModelState.AddModelError("", "Ya existe un rol con ese nombre.");
                    return View();
                }
                var resultado = await _roleManager.CreateAsync(new IdentityRole(roleName.Trim()));
                if (!resultado.Succeeded)
                {
                    ModelState.AddModelError("", "No se pudo crear el rol. Revise el nombre.");
                    return View();
                }
                TempData["Mensaje"] = "Rol creado.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al crear el rol.");
                ModelState.AddModelError("", "No se pudo crear el rol. Intente de nuevo.");
                return View();
            }
        }

        // ======================= EDITAR =======================

        // GET: Rol/Edit/5
        public async Task<IActionResult> Edit(string id)
        {
            if (string.IsNullOrEmpty(id)) return NotFound();
            try
            {
                var role = await _roleManager.FindByIdAsync(id);
                if (role == null) return NotFound();
                return View(role);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al abrir el rol para editar.");
                TempData["Error"] = "No se pudo abrir el rol. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Rol/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, string roleName)
        {
            IdentityRole? role;
            try
            {
                role = await _roleManager.FindByIdAsync(id);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al consultar el rol.");
                TempData["Error"] = "No se pudo actualizar el rol. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
            if (role == null) return NotFound();

            if (string.IsNullOrWhiteSpace(roleName))
            {
                ModelState.AddModelError("", "El nombre del rol no puede quedar vacío.");
                return View(role);
            }
            // Los roles base del sistema se usan en el codigo: no se renombran
            if (RolesSistema.Bloqueado(role.Name, roleName))
            {
                ModelState.AddModelError("", "Los roles base del sistema no se pueden renombrar.");
                return View(role);
            }

            try
            {
                var existente = await _roleManager.FindByNameAsync(roleName.Trim());
                if (existente != null && existente.Id != role.Id)
                {
                    ModelState.AddModelError("", "Ya existe un rol con ese nombre.");
                    return View(role);
                }
                role.Name = roleName.Trim();
                var resultado = await _roleManager.UpdateAsync(role);
                if (!resultado.Succeeded)
                {
                    ModelState.AddModelError("", "No se pudo actualizar el rol.");
                    return View(role);
                }
                TempData["Mensaje"] = "Rol actualizado.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al actualizar el rol.");
                ModelState.AddModelError("", "No se pudo actualizar el rol. Intente de nuevo.");
                return View(role);
            }
        }

        // ======================= ELIMINAR =======================

        // POST: Rol/Delete/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(string id)
        {
            try
            {
                var role = await _roleManager.FindByIdAsync(id);
                if (role == null) return NotFound();

                if (RolesSistema.EsBase(role.Name))
                {
                    TempData["Error"] = "Los roles base del sistema no se pueden eliminar.";
                    return RedirectToAction(nameof(Index));
                }
                var resultado = await _roleManager.DeleteAsync(role);
                TempData[resultado.Succeeded ? "Mensaje" : "Error"] = resultado.Succeeded ? "Rol eliminado." : "No se pudo eliminar el rol.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al eliminar el rol.");
                TempData["Error"] = "No se pudo eliminar el rol. Intente de nuevo.";
            }
            return RedirectToAction(nameof(Index));
        }
    }
    //*****************************************************************************************
}
