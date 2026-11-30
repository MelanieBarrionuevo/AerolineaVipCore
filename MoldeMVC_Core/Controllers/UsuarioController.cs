using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MoldeMVC_Core.Models;
using MoldeMVC_Core.Utilitarios.Services;

namespace MoldeMVC_Core.Controllers
{
    //******************** Controlador de Gestion de Usuarios y Roles ********************
    // Superusuario y Administrador gestionan los usuarios y sus roles.
    // Sin ViewModel: las vistas reciben IdentityUser y los roles en ViewBag,
    // y el formulario envia la lista de roles marcados.
    [Authorize(Roles = RolesSistema.Superusuario + "," + RolesSistema.Administrador)]
    public class UsuarioController : Controller
    {
        private readonly UserManager<IdentityUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly ServicioPermisos _servicioPermisos;
        private readonly ILogger<UsuarioController> _logger;

        public UsuarioController(UserManager<IdentityUser> userManager, RoleManager<IdentityRole> roleManager,
                                 ServicioPermisos servicioPermisos, ILogger<UsuarioController> logger)
        {
            _userManager = userManager;
            _roleManager = roleManager;
            _servicioPermisos = servicioPermisos;
            _logger = logger;
        }

        // ======================= LISTAR + PANEL DE ROLES =======================

        // GET: Usuario?usuarioId=...  (tabla de usuarios y, al lado, el panel de roles del elegido)
        public async Task<IActionResult> Index(string? usuarioId)
        {
            var usuarios = new List<IdentityUser>();
            var rolesPorUsuario = new Dictionary<string, IList<string>>();
            try
            {
                usuarios = await _userManager.Users.OrderBy(u => u.UserName).ToListAsync();
                foreach (var user in usuarios)
                {
                    rolesPorUsuario[user.Id] = await _userManager.GetRolesAsync(user);
                }

                if (!string.IsNullOrEmpty(usuarioId))
                {
                    var seleccionado = usuarios.FirstOrDefault(u => u.Id == usuarioId);
                    if (seleccionado == null)
                    {
                        TempData["Error"] = "El usuario ya no existe.";
                    }
                    else
                    {
                        ViewBag.Seleccionado = seleccionado;
                        await CargarRolesAsync(rolesPorUsuario[seleccionado.Id]);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al listar los usuarios.");
                TempData["Error"] = "No se pudieron cargar los usuarios. Intente de nuevo.";
            }
            ViewBag.RolesPorUsuario = rolesPorUsuario;
            return View(usuarios);
        }

        // ======================= EDITAR ROLES =======================

        // GET: Usuario/EditarRoles?usuarioId=...  (pantalla completa, igual que la guia)
        public async Task<IActionResult> EditarRoles(string usuarioId)
        {
            if (string.IsNullOrEmpty(usuarioId)) return NotFound();
            var user = await _userManager.FindByIdAsync(usuarioId);
            if (user == null) return NotFound();
            await CargarRolesAsync(await _userManager.GetRolesAsync(user));
            return View(user);
        }

        // POST: Usuario/EditarRoles  (lo usan el panel lateral y la pantalla EditarRoles)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditarRoles(string usuarioId, string[] roles, bool desdePanel = false)
        {
            var user = await _userManager.FindByIdAsync(usuarioId);
            if (user == null) return NotFound();

            try
            {
                var rolesActuales = await _userManager.GetRolesAsync(user);
                var rolesExistentes = await _roleManager.Roles.Select(r => r.Name!).ToListAsync();
                var rolesSeleccionados = (roles ?? Array.Empty<string>())
                    .Where(rolesExistentes.Contains).Distinct().ToList();

                // Validacion en el servidor: solo el Superusuario da o quita roles elevados
                if (!User.IsInRole(RolesSistema.Superusuario))
                {
                    if (rolesActuales.Contains(RolesSistema.Superusuario))
                    {
                        TempData["Error"] = "Solo el Superusuario puede cambiar los roles de otro Superusuario.";
                        return Volver(desdePanel, user.Id);
                    }
                    var cambiaElevados = RolesSistema.Elevados.Any(r => rolesActuales.Contains(r) != rolesSeleccionados.Contains(r));
                    if (cambiaElevados)
                    {
                        TempData["Error"] = "Solo el Superusuario puede asignar o quitar los roles Superusuario y Administrador.";
                        return Volver(desdePanel, user.Id);
                    }
                }
                // No se puede quitar el rol Superusuario a uno mismo (evita quedar sin acceso)
                if (user.Id == _userManager.GetUserId(User) && rolesActuales.Contains(RolesSistema.Superusuario)
                    && !rolesSeleccionados.Contains(RolesSistema.Superusuario))
                {
                    TempData["Error"] = "No puede quitarse a sí mismo el rol Superusuario.";
                    return Volver(desdePanel, user.Id);
                }

                // Solo se quitan y agregan los roles que cambiaron
                var quitar = rolesActuales.Except(rolesSeleccionados).ToList();
                var agregar = rolesSeleccionados.Except(rolesActuales).ToList();
                if (quitar.Count > 0)
                {
                    var r1 = await _userManager.RemoveFromRolesAsync(user, quitar);
                    if (!r1.Succeeded) throw new InvalidOperationException(string.Join("; ", r1.Errors.Select(e => e.Description)));
                }
                if (agregar.Count > 0)
                {
                    var r2 = await _userManager.AddToRolesAsync(user, agregar);
                    if (!r2.Succeeded) throw new InvalidOperationException(string.Join("; ", r2.Errors.Select(e => e.Description)));
                }

                // Copia al usuario los permisos de todos sus roles (union de claims)
                await _servicioPermisos.SincronizarPermisosUsuarioAsync(user, rolesSeleccionados);

                // Actualiza la estampa de seguridad para refrescar la sesion del usuario
                await _userManager.UpdateSecurityStampAsync(user);

                TempData["Mensaje"] = "Roles de " + user.UserName + " actualizados.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al actualizar los roles del usuario {Usuario}.", user.UserName);
                TempData["Error"] = "No se pudieron actualizar los roles. Intente de nuevo.";
            }
            return Volver(desdePanel, user.Id);
        }

        // ======================= METODOS DE APOYO =======================

        private IActionResult Volver(bool desdePanel, string usuarioId)
        {
            return desdePanel
                ? RedirectToAction(nameof(Index), new { usuarioId })
                : RedirectToAction(nameof(Index));
        }

        // Roles existentes y roles del usuario para las casillas del formulario
        private async Task CargarRolesAsync(IList<string> rolesUsuario)
        {
            ViewBag.RolesExistentes = await _roleManager.Roles.OrderBy(r => r.Name).Select(r => r.Name!).ToListAsync();
            ViewBag.RolesUsuario = rolesUsuario;
            // El Superusuario puede dar o quitar Superusuario/Administrador; el Administrador no
            ViewBag.PuedeAsignarElevados = User.IsInRole(RolesSistema.Superusuario);
        }
    }
    //*************************************************************************************
}
