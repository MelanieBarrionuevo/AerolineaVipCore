using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Driver;
using MoldeMVC_Core.Controllers;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;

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

        // Comprueba que cada ruta abre (200) o que manda a Acceso denegado
        private static async Task AbreAsync(HttpClient cliente, params string[] rutas)
        {
            foreach (var ruta in rutas)
            {
                var respuesta = await cliente.GetAsync(ruta);
                Assert.True(respuesta.StatusCode == HttpStatusCode.OK, ruta + " respondió " + (int)respuesta.StatusCode);
            }
        }

        private static async Task DeniegaAsync(HttpClient cliente, params string[] rutas)
        {
            foreach (var ruta in rutas)
            {
                var respuesta = await cliente.GetAsync(ruta);
                Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
                Assert.Contains("/Identity/Account/AccessDenied", respuesta.Headers.Location?.ToString());
            }
        }

        // Datos reales de otro usuario (solo lectura): una reserva y un comprobante que no son de cliente1
        private async Task<(string ReservaId, string CodigoReserva, string NumeroComprobante)> DatosDeOtroUsuarioAsync()
        {
            using var alcance = _fabrica.Services.CreateScope();
            var usuarios = alcance.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var contexto = alcance.ServiceProvider.GetRequiredService<AerolineaMongoContext>();
            var idCliente = (await usuarios.FindByNameAsync("cliente1"))!.Id;

            var ajenas = await contexto.Reservas.Find(r => r.usuarioId != idCliente).ToListAsync();
            var reserva = ajenas.First();
            var compra = await contexto.Compras
                .Find(Builders<Compra>.Filter.In(c => c.reservaId, ajenas.Select(r => r._id)) & Builders<Compra>.Filter.SizeGt(c => c.comprobantes, 0))
                .FirstAsync();
            return (reserva._id, reserva.codigoReserva ?? "",compra.comprobantes.First(c => c.tipo == "FACTURA").numero);
        }

        [Fact(DisplayName = "CP-005 · Búsqueda por origen, destino y fecha: la búsqueda válida muestra resultados")]
        public async Task CP005_BusquedaValida()
        {
            var cliente = NuevoCliente();
            // La ruta Quito - Guayaquil opera los martes
            var martes = DateTime.Today.AddDays(1);
            while (martes.DayOfWeek != DayOfWeek.Tuesday) martes = martes.AddDays(1);

            var respuesta = await cliente.GetAsync("/Busqueda/Resultados?origen=UIO&destino=GYE&pasajeros=1&fecha=" + martes.ToString("yyyy-MM-dd"));

            // No redirige al formulario: muestra la pagina de resultados de ese dia
            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        }

        [Fact(DisplayName = "CP-016 · Consulta de reservas propias: el cliente no ve ni abre reservas de otro usuario")]
        public async Task CP016_ConsultaDeReservasPropias()
        {
            var otro = await DatosDeOtroUsuarioAsync();
            var cliente = NuevoCliente();
            await IniciarSesionAsync(cliente, "cliente1", "123");

            var lista = await cliente.GetAsync("/MiReserva");
            Assert.Equal(HttpStatusCode.OK, lista.StatusCode);
            Assert.DoesNotContain("<td>" + otro.CodigoReserva + "</td>", await lista.Content.ReadAsStringAsync());

            var ajena = await cliente.GetAsync("/MiReserva/Gestionar/" + otro.ReservaId);
            Assert.Equal(HttpStatusCode.NotFound, ajena.StatusCode);
        }

        [Fact(DisplayName = "CP-022 · Consulta de comprobante: el cliente solo descarga sus comprobantes")]
        public async Task CP022_ConsultaDeComprobante()
        {
            var otro = await DatosDeOtroUsuarioAsync();

            // El cliente no ve ni descarga el comprobante de otro usuario
            var cliente = NuevoCliente();
            await IniciarSesionAsync(cliente, "cliente1", "123");
            var lista = await cliente.GetAsync("/Comprobante");
            Assert.Equal(HttpStatusCode.OK, lista.StatusCode);
            Assert.DoesNotContain("<td>" + otro.NumeroComprobante + "</td>", await lista.Content.ReadAsStringAsync());
            Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync("/Comprobante/Pdf/" + otro.NumeroComprobante)).StatusCode);

            // Con el permiso Compras.Ver el mismo comprobante se descarga en PDF
            var admin = NuevoCliente();
            await IniciarSesionAsync(admin, "superadmin", "123");
            var pdf = await admin.GetAsync("/Comprobante/Pdf/" + otro.NumeroComprobante);
            Assert.Equal(HttpStatusCode.OK, pdf.StatusCode);
            Assert.Equal("application/pdf", pdf.Content.Headers.ContentType?.MediaType);
        }

        [Fact(DisplayName = "CP-023 · Asistencia desde counter: el counter atiende la operación sin funciones administrativas")]
        public async Task CP023_AsistenciaDesdeCounter()
        {
            var cliente = NuevoCliente();
            await IniciarSesionAsync(cliente, "Counter", "123");

            await AbreAsync(cliente, "/Reserva", "/Asignacion", "/Compra", "/Pasajero", "/CheckIn");
            await DeniegaAsync(cliente, "/Admin", "/Usuario", "/Rol", "/Vuelo/Create", "/Catalogo/Create");
        }

        [Fact(DisplayName = "CP-024 · Gestión administrativa: el administrador gestiona vuelos, aeronaves y usuarios")]
        public async Task CP024_GestionAdministrativa()
        {
            var cliente = NuevoCliente();
            await IniciarSesionAsync(cliente, "Administrador", "123");

            await AbreAsync(cliente, "/Admin", "/Vuelo", "/Vuelo/Create", "/Aeronave", "/Ruta/Create", "/Usuario");
            // Roles y permisos quedan solo para el Superusuario
            await DeniegaAsync(cliente, "/Rol", "/Permiso/Listar");
        }

        [Fact(DisplayName = "CP-025 · Reporte de ocupación: el administrador genera el reporte con fecha de corte")]
        public async Task CP025_ReporteDeOcupacionEnServidor()
        {
            var cliente = NuevoCliente();
            await IniciarSesionAsync(cliente, "Administrador", "123");
            var desde = DateTime.Today.AddDays(-30).ToString("yyyy-MM-dd");
            var hasta = DateTime.Today.AddDays(30).ToString("yyyy-MM-dd");

            var respuesta = await cliente.GetAsync("/Admin/Reportes?consulta=ocupacion&desde=" + desde + "&hasta=" + hasta);
            var html = await respuesta.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            Assert.Contains("Disponibles", html);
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
