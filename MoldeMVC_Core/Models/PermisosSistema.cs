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
    }
    //*********************************************************************************
}
