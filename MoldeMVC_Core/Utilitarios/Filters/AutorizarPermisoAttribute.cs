using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using MoldeMVC_Core.Utilitarios.Services;

namespace MoldeMVC_Core.Utilitarios.Filters
{
    //******************** Filtro de Autorizacion Personalizado por Permiso ********************
    // Uso: [AutorizarPermiso("Vuelos", "Crear")] sobre la accion del controlador
    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = true)]
    public class AutorizarPermisoAttribute : TypeFilterAttribute
    {
        public AutorizarPermisoAttribute(string modulo, string accion)
            : base(typeof(AutorizarPermisoFilter))
        {
            Arguments = new object[] { modulo, accion };
        }
    }

    // Filtro asincrono que valida el permiso del usuario antes de ejecutar la accion
    public class AutorizarPermisoFilter : IAsyncAuthorizationFilter
    {
        private readonly string _modulo;
        private readonly string _accion;
        private readonly ServicioPermisos _servicioPermisos;

        public AutorizarPermisoFilter(string modulo, string accion, ServicioPermisos servicioPermisos)
        {
            _modulo = modulo;
            _accion = accion;
            _servicioPermisos = servicioPermisos;
        }

        public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
        {
            var usuario = context.HttpContext.User;

            if (usuario == null || usuario.Identity?.IsAuthenticated != true)
            {
                context.Result = new ChallengeResult();
                return;
            }

            if (!await _servicioPermisos.TienePermisoAsync(usuario, _modulo, _accion))
            {
                // Bloquea el acceso si no posee el permiso activo (pagina de acceso denegado)
                context.Result = new ForbidResult();
            }
        }
    }
    //*****************************************************************************************
}
