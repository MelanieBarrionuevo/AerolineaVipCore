using System.ComponentModel.DataAnnotations;
using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using MoldeMVC_Core.Controllers;
using MoldeMVC_Core.Models;
using MoldeMVC_Core.Utilitarios.Filters;

namespace AerolineaVip.Pruebas
{
    // RF-051 / RF-024 / RF-005: validaciones del servidor (Data Annotations) y permisos por rol
    public class PruebasValidacionYPermisos
    {
        private static List<ValidationResult> Validar(object modelo)
        {
            var resultados = new List<ValidationResult>();
            Validator.TryValidateObject(modelo, new ValidationContext(modelo), resultados, true);
            return resultados;
        }

        [Fact(DisplayName = "CP-001 · Registro válido: datos completos se aceptan y datos inválidos se informan")]
        public void CP001_RegistroValido()
        {
            // Reglas del formulario de registro (Register.cshtml.cs, InputModel)
            var valido = new MoldeMVC_Core.Areas.Identity.Pages.Account.RegisterModel.InputModel
            {
                Nombres = "María José",
                Apellidos = "Pérez Torres",
                UserName = "cliente.prueba",
                Email = "cliente.prueba@correo.com",
                Password = "123",
                ConfirmPassword = "123",
                Rol = RolesSistema.Pasajero
            };
            Assert.Empty(Validar(valido));

            // Contraseñas distintas, correo mal escrito y usuario con caracteres no permitidos
            var invalido = new MoldeMVC_Core.Areas.Identity.Pages.Account.RegisterModel.InputModel
            {
                Nombres = "María José",
                Apellidos = "Pérez Torres",
                UserName = "cliente prueba!",
                Email = "no-es-correo",
                Password = "123",
                ConfirmPassword = "456"
            };
            var errores = Validar(invalido).Select(r => r.ErrorMessage).ToList();
            Assert.Contains("Las contraseñas no coinciden.", errores);
            Assert.Contains("El correo no tiene un formato válido.", errores);
            Assert.Contains("El usuario solo admite letras, números, punto o guion bajo.", errores);
        }

        [Fact(DisplayName = "CP-014 · Datos obligatorios del pasajero: sin nombres ni documento se informa el error")]
        public void CP014_DatosObligatoriosDelPasajero()
        {
            // Reglas de la clase de metadatos de Partial_Pasajero.cs
            var errores = Validar(new PasajeroMetadata()).Select(r => r.ErrorMessage).ToList();

            Assert.Contains("Los nombres son obligatorios.", errores);
            Assert.Contains("Los apellidos son obligatorios.", errores);
            Assert.Contains("El número de documento es obligatorio.", errores);
        }

        [Fact(DisplayName = "CP-027 · Validación en servidor: datos inválidos se rechazan sin depender del navegador")]
        public void CP027_ValidacionEnServidor()
        {
            // Correo con formato invalido (Data Annotation)
            var metadatos = new PasajeroMetadata { nombres = "Ana", apellidos = "Pérez", numeroDocumento = "1712345678", correo = "no-es-correo" };
            Assert.Contains(Validar(metadatos), r => r.ErrorMessage == "El correo no tiene un formato válido.");

            // Cedula que no tiene 10 digitos y fecha de nacimiento futura (IValidatableObject)
            var pasajero = new Pasajero
            {
                numeroDocumento = "123",
                nombres = "Ana",
                apellidos = "Pérez",
                fechaNacimiento = DateTime.Today.AddDays(1),
                tipoDocumento = new TipoDocumento { codigo = "CEDULA" }
            };
            var errores = pasajero.Validate(new ValidationContext(pasajero)).Select(r => r.ErrorMessage).ToList();
            Assert.Contains("La cédula debe tener 10 dígitos.", errores);
            Assert.Contains("La fecha de nacimiento no puede ser futura.", errores);

            // Busqueda con parametros invalidos enviados directamente al servidor
            var busqueda = Itinerario.ValidarBusqueda("UIO", "UIO", new DateTime(2020, 1, 1), 9, DateTime.Today);
            Assert.Contains("El destino debe ser distinto del origen.", busqueda);
            Assert.Contains("La fecha de salida no puede ser anterior a hoy.", busqueda);
            Assert.Contains("La cantidad de pasajeros debe estar entre 1 y 7.", busqueda);
        }

        [Fact(DisplayName = "PU-08 · Validación de datos: un pasajero completo y correcto no tiene errores")]
        public void PU08_PasajeroValido()
        {
            var metadatos = new PasajeroMetadata { nombres = "Ana", apellidos = "Pérez", numeroDocumento = "1712345678", correo = "ana@correo.com" };
            Assert.Empty(Validar(metadatos));
        }

        [Fact(DisplayName = "PU-07 · Permisos: solo el Superusuario asigna roles elevados")]
        public void PU07_PermisosDeRoles()
        {
            // Un Administrador no puede dar el rol Superusuario
            Assert.NotNull(RolesSistema.ErrorCambioRoles(false, false,
                new List<string> { RolesSistema.Pasajero }, new List<string> { RolesSistema.Superusuario }));
            // El Superusuario si puede
            Assert.Null(RolesSistema.ErrorCambioRoles(true, false,
                new List<string> { RolesSistema.Pasajero }, new List<string> { RolesSistema.Administrador }));
            // Sin el permiso del modulo no se ve el modulo
            Assert.False(ModulosSistema.PuedeVer(ModulosSistema.Catalogos, false, new HashSet<string>()));
            Assert.True(ModulosSistema.PuedeVer(ModulosSistema.Catalogos, false, new HashSet<string> { "Catalogos.Ver" }));
        }

        [Fact(DisplayName = "CP-004 · Acceso administrativo: Admin y Catálogo están protegidos por rol y permiso")]
        public void CP004_ProteccionDeControladores()
        {
            // AdminController: solo Superusuario y Administrador
            var roles = typeof(AdminController).GetCustomAttribute<AuthorizeAttribute>()?.Roles ?? "";
            Assert.Contains(RolesSistema.Administrador, roles);
            Assert.DoesNotContain(RolesSistema.Pasajero, roles);

            // CatalogoController: sus 8 acciones exigen un permiso
            var acciones = typeof(CatalogoController).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
            Assert.Equal(8, acciones.Length);
            Assert.All(acciones, a => Assert.NotNull(a.GetCustomAttribute<AutorizarPermisoAttribute>()));
        }
    }
}
