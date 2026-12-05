namespace MoldeMVC_Core.Models
{
    //******************** Constantes de roles, modulos y acciones (sin ViewModel) ********************
    // Los permisos se guardan como claims "Permission" = "Modulo.Accion" en AspNetRoleClaims

    // Catalogo de modulos del sistema (uno por cada coleccion de MongoDB con CRUD)
    public static class ModulosSistema
    {
        public const string Catalogos = "Catalogos";
        public const string Aeropuertos = "Aeropuertos";
        public const string Rutas = "Rutas";
        public const string Aeronaves = "Aeronaves";
        public const string Vuelos = "Vuelos";
        public const string Itinerarios = "Itinerarios";
        public const string Pasajeros = "Pasajeros";
        public const string Reservas = "Reservas";
        public const string Asignaciones = "Asignaciones";
        public const string Compras = "Compras";
        public const string DatosEmisor = "DatosEmisor";

        public static List<string> ObtenerTodos()
        {
            return new List<string> { Vuelos, Itinerarios, Rutas, Aeropuertos, Aeronaves, Pasajeros, Reservas, Asignaciones, Compras, Catalogos, DatosEmisor };
        }

        // Permiso en el formato que se guarda como claim: "Vuelos.Ver"
        public static string Permiso(string modulo, string accion) => modulo + "." + accion;

        // Todos los permisos validos del sistema (11 modulos x 4 acciones)
        public static HashSet<string> PermisosValidos()
        {
            return ObtenerTodos().SelectMany(m => AccionesPermiso.Todas.Select(a => Permiso(m, a))).ToHashSet();
        }

        // Matriz de la pantalla de permisos: por modulo, cada accion con su permiso y si el rol ya lo tiene
        public static List<(string Nombre, List<(string Accion, string Permiso, bool Marcado)> Celdas)> MatrizPermisos(HashSet<string> marcados)
        {
            return ObtenerTodos()
                .Select(m => (ObtenerNombreMostrar(m),
                    AccionesPermiso.Todas.Select(a => (a, Permiso(m, a), marcados.Contains(Permiso(m, a)))).ToList()))
                .ToList();
        }

        // Permisos marcados en el formulario que existen en el sistema, sin repetir
        public static List<string> PermisosElegidos(string[]? permisos)
        {
            var validos = PermisosValidos();
            return (permisos ?? Array.Empty<string>()).Where(validos.Contains).Distinct().ToList();
        }

        // Claims de tipo "Permission" de un rol (los que se reemplazan al guardar)
        public static List<System.Security.Claims.Claim> ClaimsDePermiso(IList<System.Security.Claims.Claim> claims)
        {
            return claims.Where(c => c.Type == "Permission").ToList();
        }

        // Menus del encabezado: (nombre, controlador) de los modulos que el usuario puede ver
        public static List<(string Nombre, string Controlador)> MenuAdministracion(bool esSuper, HashSet<string> permisos)
        {
            return new[] {
                (Vuelos, "Vuelo"), (Itinerarios, "Itinerario"), (Rutas, "Ruta"), (Aeropuertos, "Aeropuerto"),
                (Aeronaves, "Aeronave"), (Pasajeros, "Pasajero"), (Catalogos, "Catalogo"), (DatosEmisor, "DatosEmisor") }
                .Where(m => PuedeVer(m.Item1, esSuper, permisos))
                .Select(m => (ObtenerNombreMostrar(m.Item1), m.Item2))
                .ToList();
        }

        public static List<(string Nombre, string Controlador)> MenuOperacion(bool esSuper, HashSet<string> permisos)
        {
            return new[] { (Reservas, "Reserva"), (Asignaciones, "Asignacion"), (Compras, "Compra") }
                .Where(m => PuedeVer(m.Item1, esSuper, permisos))
                .Select(m => (ObtenerNombreMostrar(m.Item1), m.Item2))
                .ToList();
        }

        // El Superusuario ve todo; los demas, los modulos con permiso "Modulo.Ver"
        public static bool PuedeVer(string modulo, bool esSuper, HashSet<string> permisos)
        {
            return esSuper || permisos.Contains(Permiso(modulo, AccionesPermiso.Ver));
        }

        // Accesos del panel de Administracion: titulo, pantalla y enlaces que el rol puede abrir
        // (solo las tarjetas que tienen al menos un enlace)
        public static List<(string Titulo, int Pantalla, List<(string Texto, string Controlador, string Accion)> Enlaces)> AccesosAdministracion(bool esSuper, HashSet<string> permisos)
        {
            var accesos = new List<(string Titulo, int Pantalla, List<(string Texto, string Controlador, string Accion)> Enlaces)>
            {
                ("Administrar vuelos e itinerarios", 18, new[] {
                    (Vuelos, "Vuelos", "Vuelo"), (Itinerarios, "Itinerarios", "Itinerario"),
                    (Rutas, "Rutas y frecuencias", "Ruta"), (Aeropuertos, "Aeropuertos", "Aeropuerto") }
                    .Where(m => PuedeVer(m.Item1, esSuper, permisos)).Select(m => (m.Item2, m.Item3, "Index")).ToList()),
                ("Gestionar aeronaves", 19, new[] { (Aeronaves, "Aeronaves", "Aeronave") }
                    .Where(m => PuedeVer(m.Item1, esSuper, permisos)).Select(m => (m.Item2, m.Item3, "Index")).ToList()),
                ("Usuarios, pasajeros y reservas", 20, new[] { ("Usuarios y roles", "Usuario", "Index") }.ToList()
                    .Concat(new[] { (Pasajeros, "Pasajeros", "Pasajero"), (Reservas, "Reservas", "Reserva"),
                                    (Asignaciones, "Asignaciones y check-in", "Asignacion"), (Compras, "Compras y pagos", "Compra") }
                        .Where(m => PuedeVer(m.Item1, esSuper, permisos)).Select(m => (m.Item2, m.Item3, "Index"))).ToList()),
                ("Consultas y reportes", 21, new List<(string, string, string)> { ("Abrir consultas", "Admin", "Reportes") })
            };
            return accesos.Where(a => a.Enlaces.Count > 0).ToList();
        }

        public static string ObtenerNombreMostrar(string modulo)
        {
            return modulo switch
            {
                Catalogos => "Catálogos",
                Aeropuertos => "Aeropuertos",
                Rutas => "Rutas y frecuencias",
                Aeronaves => "Aeronaves",
                Vuelos => "Vuelos",
                Itinerarios => "Itinerarios",
                Pasajeros => "Pasajeros",
                Reservas => "Reservas",
                Asignaciones => "Asignaciones y check-in",
                Compras => "Compras, pagos y comprobantes",
                DatosEmisor => "Datos del emisor",
                _ => modulo
            };
        }
    }

    // Acciones estandar del CRUD que se controlan mediante claims
    public static class AccionesPermiso
    {
        public const string Crear = "Crear";
        public const string Ver = "Ver";
        public const string Actualizar = "Actualizar";
        public const string Eliminar = "Eliminar";

        public static readonly string[] Todas = { Ver, Crear, Actualizar, Eliminar };
    }

    // Roles del sistema (entrega: Superusuario, Administrador, Counter y Pasajero)
    public static class RolesSistema
    {
        public const string Superusuario = "Superusuario";
        public const string Administrador = "Administrador";
        public const string Counter = "Counter";
        public const string Pasajero = "Pasajero";

        public static readonly string[] Todos = { Superusuario, Administrador, Counter, Pasajero };

        // Roles con privilegios elevados: solo los asigna el Superusuario
        public static readonly string[] Elevados = { Superusuario, Administrador };

        // Rol base del sistema (se usa en el codigo): no se renombra ni se elimina
        public static bool EsBase(string? nombre)
        {
            return Todos.Contains(nombre);
        }

        // El cambio de nombre esta bloqueado si el rol es base y el nombre cambia
        public static bool Bloqueado(string? nombreActual, string nombreNuevo)
        {
            return EsBase(nombreActual) && nombreActual != nombreNuevo.Trim();
        }

        // ---------- Usuarios y sus roles ----------

        // Casillas del panel de roles: cada rol, si el usuario lo tiene, si esta bloqueado
        // (el Administrador no da ni quita Superusuario/Administrador) y el id de la casilla
        public static List<(string Rol, bool Marcado, bool Bloqueado, string IdCasilla)> OpcionesRoles(List<string> existentes, IList<string> delUsuario, bool puedeElevados)
        {
            return existentes
                .Select((r, i) => (r, delUsuario.Contains(r), !puedeElevados && Elevados.Contains(r), "rol_" + i))
                .ToList();
        }

        // Roles marcados en el formulario que existen, sin repetir
        public static List<string> Elegidos(string[]? roles, List<string> existentes)
        {
            return (roles ?? Array.Empty<string>()).Where(existentes.Contains).Distinct().ToList();
        }

        // Reglas del cambio de roles. Devuelve el mensaje de error o null si se permite
        public static string? ErrorCambioRoles(bool esSuperusuario, bool esElMismo, IList<string> actuales, List<string> seleccionados)
        {
            // Solo el Superusuario da o quita roles elevados
            if (!esSuperusuario)
            {
                if (actuales.Contains(Superusuario))
                {
                    return "Solo el Superusuario puede cambiar los roles de otro Superusuario.";
                }
                if (Elevados.Any(r => actuales.Contains(r) != seleccionados.Contains(r)))
                {
                    return "Solo el Superusuario puede asignar o quitar los roles Superusuario y Administrador.";
                }
            }
            // No se puede quitar el rol Superusuario a uno mismo (evita quedar sin acceso)
            if (esElMismo && actuales.Contains(Superusuario) && !seleccionados.Contains(Superusuario))
            {
                return "No puede quitarse a sí mismo el rol Superusuario.";
            }
            return null;
        }

        // Solo se quitan y agregan los roles que cambiaron
        public static (List<string> Quitar, List<string> Agregar) CambiosDeRoles(IList<string> actuales, List<string> seleccionados)
        {
            return (actuales.Except(seleccionados).ToList(), seleccionados.Except(actuales).ToList());
        }

        // Filas de la tabla de usuarios: usuario, sus roles y el color de la fila elegida
        public static List<(Microsoft.AspNetCore.Identity.IdentityUser Usuario, IList<string> Roles, string ClaseFila)> FilasUsuarios(
            List<Microsoft.AspNetCore.Identity.IdentityUser> usuarios, Dictionary<string, IList<string>> rolesPorUsuario, string? seleccionadoId)
        {
            return usuarios
                .Select(u => (u, rolesPorUsuario.GetValueOrDefault(u.Id) ?? new List<string>(), u.Id == seleccionadoId ? "table-primary" : ""))
                .ToList();
        }
    }
    //*********************************************************************************
}
