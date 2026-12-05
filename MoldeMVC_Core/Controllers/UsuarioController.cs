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
    // Sin ViewModel: la tabla recibe la lista de filas (usuario, roles) y el panel
    // recibe IdentityUser y las casillas de roles en ViewData.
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
            try
            {
                var usuarios = await _userManager.Users.OrderBy(u => u.UserName).ToListAsync();
                var rolesPorUsuario = new Dictionary<string, IList<string>>();
                foreach (var user in usuarios)
                {
                    rolesPorUsuario[user.Id] = await _userManager.GetRolesAsync(user);
                }

                IdentityUser? seleccionado = null;
                if (!string.IsNullOrEmpty(usuarioId))
                {
                    seleccionado = await _userManager.FindByIdAsync(usuarioId);
                    if (seleccionado == null)
                    {
                        TempData["Error"] = "El usuario ya no existe.";
                    }
                    else
                    {
                        // Panel lateral con las casillas de roles del usuario elegido
                        var existentes = await _roleManager.Roles.OrderBy(r => r.Name).Select(r => r.Name!).ToListAsync();
                        ViewData["Seleccionado"] = seleccionado;
                        ViewData["CorreoSeleccionado"] = string.IsNullOrEmpty(seleccionado.Email) ? "—" : seleccionado.Email;
                        ViewData["OpcionesRoles"] = RolesSistema.OpcionesRoles(existentes, rolesPorUsuario[seleccionado.Id], User.IsInRole(RolesSistema.Superusuario));
                        ViewData["DesdePanel"] = true;
                        ViewData["DesdePanelTexto"] = "true"; // valor del campo oculto (un bool se escribiria como "value")
                    }
                }

                // Con panel abierto la tabla ocupa 8 columnas; sin panel, todo el ancho
                ViewData["ClaseTabla"] = seleccionado == null ? "col-12" : "col-lg-8";
                return View(RolesSistema.FilasUsuarios(usuarios, rolesPorUsuario, seleccionado?.Id));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al listar los usuarios.");
                TempData["Error"] = "No se pudieron cargar los usuarios. Intente de nuevo.";
                ViewData["ClaseTabla"] = "col-12";
                return View(new List<(IdentityUser Usuario, IList<string> Roles, string ClaseFila)>());
            }
        }

        // ======================= EDITAR ROLES =======================

        // GET: Usuario/EditarRoles?usuarioId=...  (pantalla completa, igual que la guia)
        public async Task<IActionResult> EditarRoles(string usuarioId)
        {
            if (string.IsNullOrEmpty(usuarioId)) return NotFound();
            try
            {
                var user = await _userManager.FindByIdAsync(usuarioId);
                if (user == null) return NotFound();

                var existentes = await _roleManager.Roles.OrderBy(r => r.Name).Select(r => r.Name!).ToListAsync();
                ViewData["OpcionesRoles"] = RolesSistema.OpcionesRoles(existentes, await _userManager.GetRolesAsync(user), User.IsInRole(RolesSistema.Superusuario));
                ViewData["DesdePanel"] = false;
                ViewData["DesdePanelTexto"] = "false"; // valor del campo oculto (un bool se escribiria como "value")
                return View(user);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al abrir los roles del usuario.");
                TempData["Error"] = "No se pudieron cargar los roles del usuario. Intente de nuevo.";
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Usuario/EditarRoles  (lo usan el panel lateral y la pantalla EditarRoles)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditarRoles(string usuarioId, string[] roles, bool desdePanel = false)
        {
            try
            {
                var user = await _userManager.FindByIdAsync(usuarioId);
                if (user == null) return NotFound();

                var rolesActuales = await _userManager.GetRolesAsync(user);
                var rolesExistentes = await _roleManager.Roles.Select(r => r.Name!).ToListAsync();
                var rolesSeleccionados = RolesSistema.Elegidos(roles, rolesExistentes);

                // Validacion en el servidor (reglas en PermisosSistema)
                var error = RolesSistema.ErrorCambioRoles(User.IsInRole(RolesSistema.Superusuario),
                    user.Id == _userManager.GetUserId(User), rolesActuales, rolesSeleccionados);
                if (error != null)
                {
                    TempData["Error"] = error;
                }
                else
                {
                    // Solo se quitan y agregan los roles que cambiaron
                    var cambios = RolesSistema.CambiosDeRoles(rolesActuales, rolesSeleccionados);
                    var quito = cambios.Quitar.Count == 0 || (await _userManager.RemoveFromRolesAsync(user, cambios.Quitar)).Succeeded;
                    var agrego = cambios.Agregar.Count == 0 || (await _userManager.AddToRolesAsync(user, cambios.Agregar)).Succeeded;
                    if (!quito || !agrego)
                    {
                        TempData["Error"] = "No se pudieron actualizar los roles. Intente de nuevo.";
                    }
                    else
                    {
                        // Copia al usuario los permisos de todos sus roles (union de claims)
                        await _servicioPermisos.SincronizarPermisosUsuarioAsync(user, rolesSeleccionados);

                        // Actualiza la estampa de seguridad para refrescar la sesion del usuario
                        await _userManager.UpdateSecurityStampAsync(user);
                        TempData["Mensaje"] = "Roles de " + user.UserName + " actualizados.";
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al actualizar los roles del usuario {Usuario}.", usuarioId);
                TempData["Error"] = "No se pudieron actualizar los roles. Intente de nuevo.";
            }
            // Desde el panel se vuelve con el mismo usuario abierto
            return RedirectToAction(nameof(Index), new { usuarioId = desdePanel ? usuarioId : null });
        }
    }
    //*************************************************************************************
}
