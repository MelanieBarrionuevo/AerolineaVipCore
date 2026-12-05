using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using MoldeMVC_Core.Controllers;

namespace AerolineaVip.Pruebas
{
    // Pruebas de integracion: levantan la aplicacion en memoria (WebApplicationFactory)
    // conectada a SQL Server (Identity) y MongoDB. Requieren las dos bases encendidas
    // y los usuarios de prueba de RolesUsuarios.cs (clave "123").
    // Solo inician sesion y consultan: no crean ni modifican datos.
    public class PruebasIntegracion : IClassFixture<WebApplicationFactory<HomeController>>
    {
        private readonly WebApplicationFactory<HomeController> _fabrica;

        public PruebasIntegracion(WebApplicationFactory<HomeController> fabrica)
        {
            _fabrica = fabrica;
        }

        // Cliente que guarda la cookie de sesion y no sigue las redirecciones
        private HttpClient NuevoCliente()
        {
            return _fabrica.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
        }

        // Envia el formulario de login con el token antiforgery de la pagina
        private static async Task<HttpResponseMessage> IniciarSesionAsync(HttpClient cliente, string usuario, string clave)
        {
            var pagina = await cliente.GetStringAsync("/Identity/Account/Login");
            var token = Regex.Match(pagina, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;
            var datos = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Input.UserName"] = usuario,
                ["Input.Password"] = clave,
                ["Input.RememberMe"] = "false",
                ["__RequestVerificationToken"] = token
            });
            return await cliente.PostAsync("/Identity/Account/Login", datos);
        }

        [Fact(DisplayName = "CP-001 · Registro válido: el registro público solo ofrece el rol Pasajero")]
        public async Task CP001_RegistroPublicoSoloPasajero()
        {
            var cliente = NuevoCliente();

            // Solo se abre el formulario: no se crea ninguna cuenta
            var respuesta = await cliente.GetAsync("/Identity/Account/Register");
            var html = await respuesta.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            Assert.Contains(">Pasajero</option>", html);
            Assert.DoesNotContain(">Administrador</option>", html);
            Assert.DoesNotContain(">Superusuario</option>", html);
            Assert.DoesNotContain(">Counter</option>", html);
        }

        [Fact(DisplayName = "CP-002 · Inicio de sesión válido: acceso al área autorizada")]
        public async Task CP002_InicioDeSesionValido()
        {
            var cliente = NuevoCliente();

            var respuesta = await IniciarSesionAsync(cliente, "superadmin", "123");

            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            var admin = await cliente.GetAsync("/Admin");
            Assert.Equal(HttpStatusCode.OK, admin.StatusCode);
        }

        [Fact(DisplayName = "CP-003 · Credenciales incorrectas: acceso denegado sin revelar información")]
        public async Task CP003_CredencialesIncorrectas()
        {
            var cliente = NuevoCliente();

            var respuesta = await IniciarSesionAsync(cliente, "superadmin", "clave-equivocada");
            var html = await respuesta.Content.ReadAsStringAsync();

            // Se queda en el login con un mensaje generico (no dice si el usuario existe)
            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            Assert.Contains("Invalid login attempt.", html);
            var admin = await cliente.GetAsync("/Admin");
            Assert.Equal(HttpStatusCode.Redirect, admin.StatusCode);
            Assert.Contains("/Identity/Account/Login", admin.Headers.Location?.ToString());
        }

        [Fact(DisplayName = "CP-004 · Acceso administrativo indebido: un cliente no entra a funciones administrativas")]
        public async Task CP004_AccesoAdministrativoIndebido()
        {
            var cliente = NuevoCliente();
            await IniciarSesionAsync(cliente, "cliente1", "123");

            foreach (var ruta in new[] { "/Admin", "/Usuario", "/Catalogo/Create", "/Permiso/Listar" })
            {
                var respuesta = await cliente.GetAsync(ruta);
                Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
                Assert.Contains("/Identity/Account/AccessDenied", respuesta.Headers.Location?.ToString());
            }
        }

        [Fact(DisplayName = "CP-006 · Día de operación no válido: la búsqueda no inventa vuelos ese día")]
        public async Task CP006_BusquedaEnDiaQueNoOpera()
        {
            var cliente = NuevoCliente();
            // La ruta Quito - Guayaquil no opera los lunes
            var lunes = DateTime.Today.AddDays(1);
            while (lunes.DayOfWeek != DayOfWeek.Monday) lunes = lunes.AddDays(1);

            var respuesta = await cliente.GetAsync("/Busqueda/Resultados?origen=UIO&destino=GYE&pasajeros=1&fecha=" + lunes.ToString("yyyy-MM-dd"));

            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            Assert.StartsWith("/Busqueda", respuesta.Headers.Location?.ToString());
        }

        [Fact(DisplayName = "CP-027 · Validación en servidor: una búsqueda inválida enviada sin navegador se rechaza")]
        public async Task CP027_BusquedaInvalidaEnServidor()
        {
            var cliente = NuevoCliente();

            var respuesta = await cliente.GetAsync("/Busqueda/Resultados?origen=UIO&destino=UIO&fecha=2020-01-01&pasajeros=9");

            // No muestra resultados: vuelve al formulario de busqueda
            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            Assert.StartsWith("/Busqueda", respuesta.Headers.Location?.ToString());
        }
    }
}
