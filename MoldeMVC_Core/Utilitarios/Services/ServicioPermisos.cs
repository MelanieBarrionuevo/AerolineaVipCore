using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using MoldeMVC_Core.Models;

namespace MoldeMVC_Core.Utilitarios.Services
{
    //******************** Servicio de Verificacion y Gestion de Permisos ********************
    // Los permisos son claims "Permission" = "Modulo.Accion" en AspNetRoleClaims (SQL Server).
    public class ServicioPermisos
    {
        private readonly UserManager<IdentityUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly ILogger<ServicioPermisos> _logger;

        public ServicioPermisos(UserManager<IdentityUser> userManager, RoleManager<IdentityRole> roleManager, ILogger<ServicioPermisos> logger)
        {
            _userManager = userManager;
            _roleManager = roleManager;
            _logger = logger;
        }

        // Obtiene los permisos configurados para un rol desde AspNetRoleClaims ("Vuelos.Ver", ...)
        public async Task<HashSet<string>> ObtenerPermisosRolAsync(IdentityRole rol)
        {
            var claims = await _roleManager.GetClaimsAsync(rol);
            return claims.Where(c => c.Type == "Permission").Select(c => c.Value).ToHashSet();
        }

        // Valida en tiempo real si el usuario autenticado tiene el permiso requerido
        public async Task<bool> TienePermisoAsync(ClaimsPrincipal user, string modulo, string accion)
        {
            if (user == null || user.Identity?.IsAuthenticated != true) return false;

            // El Superusuario tiene acceso irrestricto (punto 2 de la entrega)
            if (user.IsInRole(RolesSistema.Superusuario)) return true;

            try
            {
                var usuario = await _userManager.GetUserAsync(user);
                if (usuario == null) return false;

                var roles = await _userManager.GetRolesAsync(usuario);
                foreach (var rolNombre in roles)
                {
                    var rol = await _roleManager.FindByNameAsync(rolNombre);
                    if (rol != null)
                    {
                        var claims = await _roleManager.GetClaimsAsync(rol);
                        if (claims.Any(c => c.Type == "Permission" && c.Value == $"{modulo}.{accion}"))
                        {
                            return true;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                // Si no se puede consultar, se niega el acceso (nunca se concede por error)
                _logger.LogError(ex, "Error al verificar el permiso {Modulo}.{Accion}.", modulo, accion);
            }
            return false;
        }

        // Todos los permisos del usuario en una sola consulta (lo usa el menu para no repetir consultas)
        public async Task<HashSet<string>> ObtenerPermisosUsuarioAsync(ClaimsPrincipal user)
        {
            var permisos = new HashSet<string>();
            if (user == null || user.Identity?.IsAuthenticated != true) return permisos;
            try
            {
                var usuario = await _userManager.GetUserAsync(user);
                if (usuario == null) return permisos;
                foreach (var rolNombre in await _userManager.GetRolesAsync(usuario))
                {
                    var rol = await _roleManager.FindByNameAsync(rolNombre);
                    if (rol == null) continue;
                    foreach (var claim in (await _roleManager.GetClaimsAsync(rol)).Where(c => c.Type == "Permission"))
                    {
                        permisos.Add(claim.Value);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al consultar los permisos del usuario.");
            }
            return permisos;
        }

        // Copia al usuario los permisos de TODOS sus roles (union), como claims del usuario
        public async Task SincronizarPermisosUsuarioAsync(IdentityUser user, IEnumerable<string> roles)
        {
            var permisos = new HashSet<string>();
            foreach (var roleName in roles)
            {
                var role = await _roleManager.FindByNameAsync(roleName);
                if (role == null) continue;
                foreach (var claim in (await _roleManager.GetClaimsAsync(role)).Where(c => c.Type == "Permission"))
                {
                    permisos.Add(claim.Value);
                }
            }

            var userClaims = await _userManager.GetClaimsAsync(user);
            var anteriores = userClaims.Where(c => c.Type == "Permission").ToList();
            if (anteriores.Count > 0)
            {
                await _userManager.RemoveClaimsAsync(user, anteriores);
            }
            if (permisos.Count > 0)
            {
                await _userManager.AddClaimsAsync(user, permisos.Select(p => new Claim("Permission", p)));
            }
        }
    }
    //*****************************************************************************************
}
