using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using MoldeMVC_Core.Models;

namespace MoldeMVC_Core.Utilitarios.Roles
{
    // Crea por codigo los roles, los usuarios iniciales, les asigna su rol
    // y carga los permisos predeterminados de cada rol (puntos 2 a 6 de la entrega)
    public static class RolesUsuarios
    {
        public static async Task InitializeRoles(IServiceProvider serviceProvider)
        {
            var roleManager = serviceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            var userManager = serviceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var logger = serviceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("RolesUsuarios");

            try
            {
                //******************** Definicion de roles reales del sistema ********************
                foreach (var role in RolesSistema.Todos)
                {
                    if (!await roleManager.RoleExistsAsync(role))
                    {
                        await roleManager.CreateAsync(new IdentityRole(role));
                    }
                }

                // El usuario con rol Superusuario se llama "superadmin". Si la base todavia tiene
                // el usuario anterior "Superusuario", se le cambia el nombre (conserva su Id, rol y clave).
                if (await userManager.FindByNameAsync("superadmin") == null)
                {
                    var anterior = await userManager.FindByNameAsync("Superusuario");
                    if (anterior != null)
                    {
                        await userManager.SetUserNameAsync(anterior, "superadmin");
                        await userManager.SetEmailAsync(anterior, "superadmin@hotmail.com");
                    }
                }

                // Usuarios semilla con sus roles. Los 5 clientes tienen el Id que usan las reservas de MongoDB.
                var users = new[]
                {
                    new { Id = (string?)null, Username = "superadmin", Email = "superadmin@hotmail.com", Password = "123", Roles = new[] { RolesSistema.Superusuario } },
                    new { Id = (string?)null, Username = "Administrador", Email = "administrador@hotmail.com", Password = "123", Roles = new[] { RolesSistema.Administrador } },
                    new { Id = (string?)null, Username = "Counter", Email = "counter@hotmail.com", Password = "123", Roles = new[] { RolesSistema.Counter } },
                    new { Id = (string?)"7c1e4a20-0001-4b6e-9a01-000000000001", Username = "cliente1", Email = "cliente1@hotmail.com", Password = "123", Roles = new[] { RolesSistema.Pasajero } },
                    new { Id = (string?)"7c1e4a20-0002-4b6e-9a01-000000000002", Username = "cliente2", Email = "cliente2@hotmail.com", Password = "123", Roles = new[] { RolesSistema.Pasajero } },
                    new { Id = (string?)"7c1e4a20-0003-4b6e-9a01-000000000003", Username = "cliente3", Email = "cliente3@hotmail.com", Password = "123", Roles = new[] { RolesSistema.Pasajero } },
                    new { Id = (string?)"7c1e4a20-0004-4b6e-9a01-000000000004", Username = "cliente4", Email = "cliente4@hotmail.com", Password = "123", Roles = new[] { RolesSistema.Pasajero } },
                    new { Id = (string?)"7c1e4a20-0005-4b6e-9a01-000000000005", Username = "cliente5", Email = "cliente5@hotmail.com", Password = "123", Roles = new[] { RolesSistema.Pasajero } }
                };
                //********************************************************************************

                foreach (var u in users)
                {
                    var user = await userManager.FindByNameAsync(u.Username);
                    if (user == null)
                    {
                        user = new IdentityUser { UserName = u.Username, Email = u.Email, EmailConfirmed = true };
                        if (u.Id != null)
                        {
                            user.Id = u.Id;
                        }
                        var resultado = await userManager.CreateAsync(user, u.Password);
                        if (!resultado.Succeeded)
                        {
                            logger.LogError("No se pudo crear el usuario {Usuario}: {Errores}", u.Username, string.Join("; ", resultado.Errors.Select(e => e.Description)));
                            continue;
                        }
                    }

                    foreach (var rol in u.Roles)
                    {
                        if (!await userManager.IsInRoleAsync(user, rol))
                        {
                            await userManager.AddToRoleAsync(user, rol);
                        }
                    }
                }

                // Permisos predeterminados (solo si el rol aun no tiene permisos: lo que configure
                // el Superusuario en "Gestion de Permisos" no se sobrescribe al reiniciar)
                var todos = ModulosSistema.ObtenerTodos();
                var administracion = new[] { ModulosSistema.Catalogos, ModulosSistema.Aeropuertos, ModulosSistema.Rutas, ModulosSistema.Aeronaves,
                                             ModulosSistema.Vuelos, ModulosSistema.Itinerarios, ModulosSistema.Pasajeros, ModulosSistema.DatosEmisor };
                var operacion = new[] { ModulosSistema.Reservas, ModulosSistema.Asignaciones, ModulosSistema.Compras };
                var crud = new[] { AccionesPermiso.Ver, AccionesPermiso.Crear, AccionesPermiso.Actualizar, AccionesPermiso.Eliminar };

                var predeterminados = new Dictionary<string, List<string>>
                {
                    // Administrador: CRUD de administracion y consulta de la operacion
                    [RolesSistema.Administrador] = administracion.SelectMany(m => crud.Select(a => m + "." + a))
                        .Concat(operacion.Select(m => m + "." + AccionesPermiso.Ver)).ToList(),
                    // Counter: consulta todo y atiende reservas, asientos, compras y pasajeros
                    [RolesSistema.Counter] = todos.Select(m => m + "." + AccionesPermiso.Ver)
                        .Concat(new[] { ModulosSistema.Reservas, ModulosSistema.Asignaciones, ModulosSistema.Compras, ModulosSistema.Pasajeros }
                            .SelectMany(m => new[] { m + "." + AccionesPermiso.Crear, m + "." + AccionesPermiso.Actualizar })).ToList(),
                    // Pasajero: consulta vuelos e itinerarios
                    [RolesSistema.Pasajero] = new List<string> { ModulosSistema.Vuelos + "." + AccionesPermiso.Ver, ModulosSistema.Itinerarios + "." + AccionesPermiso.Ver }
                };

                foreach (var (rolNombre, permisos) in predeterminados)
                {
                    var rol = await roleManager.FindByNameAsync(rolNombre);
                    if (rol == null || (await roleManager.GetClaimsAsync(rol)).Any(c => c.Type == "Permission"))
                    {
                        continue;
                    }
                    foreach (var permiso in permisos)
                    {
                        await roleManager.AddClaimAsync(rol, new Claim("Permission", permiso));
                    }
                }
            }
            catch (Exception ex)
            {
                // No se detiene la aplicacion: se registra el error en el log
                logger.LogError(ex, "Error al crear los roles y usuarios iniciales.");
            }
        }
    }
}