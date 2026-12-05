using System.Globalization;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    // ======================================================================
    // Clase parcial de Reserva: CALCULOS de la logica de negocio
    // Propiedades calculadas ([BsonIgnore], no se guardan en MongoDB) y metodos
    // con las reglas que usan los controladores.
    // ======================================================================
    public partial class Reserva
    {
        // Nombre del titular en Identity (lo pone el controlador)
        [BsonIgnore]
        public string UsuarioTexto { get; set; } = "";

        // Nombre del usuario de Identity a partir de su Id (en MongoDB solo se guarda el Id)
        public static string NombreUsuario(Dictionary<string, string> usuarios, string id)
        {
            return usuarios.TryGetValue(id, out var nombre) ? nombre : "(no registrado) " + id;
        }

        // Lo mismo para un solo usuario ya buscado (null si no existe en Identity)
        public static string NombreUsuario(Microsoft.AspNetCore.Identity.IdentityUser? usuario, string id)
        {
            return usuario == null ? "(no registrado) " + id : usuario.UserName ?? usuario.Id;
        }

        // Reserva que aun no se guarda (formulario de creacion)
        [BsonIgnore]
        public bool EsNuevo => string.IsNullOrEmpty(_id);

        // Estados del catalogo a los que puede pasar la reserva (todos si es nueva)
        public static List<Catalogo> EstadosElegibles(List<Catalogo> estados, string? estadoActual)
        {
            return estadoActual == null ? estados : estados.Where(e => EstadosPermitidos(estadoActual).Contains(e.codigo)).ToList();
        }

        [BsonIgnore]
        public List<Asignacion> Asignaciones { get; set; } = new();

        [BsonIgnore]
        public Compra? CompraDatos { get; set; }

        [BsonIgnore]
        public string Texto => (codigoReserva ?? "RV" + idSql) + " (" + estado + ")";

        [BsonIgnore]
        public string FechaCreacionTexto => fechaCreacion.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

        [BsonIgnore]
        public string ExpiraTexto => fechaExpiracion == null ? "—" : fechaExpiracion.Value.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

        // ---------- Datos del viaje ----------
        // Vuelos de la reserva en orden (cada asiento trae su Vuelo)
        [BsonIgnore]
        public List<Vuelo> VuelosReserva => Asignaciones.Where(a => a.Vuelo != null).Select(a => a.Vuelo!)
            .GroupBy(v => v._id).Select(g => g.First())
            .OrderBy(v => v.fechaOperacion).ThenBy(v => v.frecuencia.horaSalida).ToList();

        [BsonIgnore]
        public string RutaViajeTexto => VuelosReserva.Count == 0 ? "—"
            : VuelosReserva.First().ruta.origen.localidad + " → " + VuelosReserva.Last().ruta.destino.localidad;

        [BsonIgnore]
        public string FechaViajeTexto => VuelosReserva.FirstOrDefault()?.FechaTexto ?? "—";

        [BsonIgnore]
        public int CantidadPasajeros => Asignaciones.Select(a => a.pasajeroId).Distinct().Count();

        [BsonIgnore]
        public string AsientosTexto => string.Join(", ", Asignaciones.Select(a => a.AsientoTexto));

        // Total de los asientos vigentes (pendientes o confirmados)
        [BsonIgnore]
        public decimal Total => Asignaciones.Where(a => a.estado == "PENDIENTE" || a.estado == "CONFIRMADA").Sum(a => a.importeTramo);

        [BsonIgnore]
        public string TotalTexto => Catalogo.Dinero(Total) + " USD";

        // Transiciones de estado aprobadas
        public static string[] EstadosPermitidos(string estadoActual)
        {
            return estadoActual switch
            {
                "PENDIENTE" => new[] { "PENDIENTE", "CONFIRMADA", "CANCELADA", "EXPIRADA" },
                "CONFIRMADA" => new[] { "CONFIRMADA", "CANCELADA" },
                _ => new[] { estadoActual }
            };
        }

        // 18.1: estado que toman sus asientos cuando la reserva cambia
        public static string? EstadoAsignaciones(string estadoReserva)
        {
            return estadoReserva switch
            {
                "CANCELADA" => "CANCELADA",
                "EXPIRADA" => "LIBERADA",
                "CONFIRMADA" => "CONFIRMADA",
                _ => null
            };
        }

        // Una reserva pendiente se conserva 24 horas o hasta 2 horas antes
        // de la primera salida, lo que ocurra primero; la venta de un vuelo se cierra 2 horas antes
        public const int HorasRetencion = 24;
        public const int HorasCierreVenta = 2;

        public static DateTime Expiracion(DateTime ahora, DateTime primeraSalida)
        {
            var porRetencion = ahora.AddHours(HorasRetencion);
            var porSalida = primeraSalida.AddHours(-HorasCierreVenta);
            return porRetencion < porSalida ? porRetencion : porSalida;
        }

        // Una reserva pagada se cancela hasta 48 horas antes de la primera salida
        public const int HorasMinimasCancelacionPagada = 48;

        // Pendiente con la fecha de expiracion ya cumplida
        public bool Vencida(DateTime ahora)
        {
            return estado == "PENDIENTE" && fechaExpiracion != null && fechaExpiracion.Value <= ahora;
        }

        // No se cancela una reserva cancelada o expirada, ni con un vuelo que ya salio
        public string? MotivoNoCancelar(IEnumerable<Vuelo> vuelos, DateTime ahora)
        {
            if (estado != "PENDIENTE" && estado != "CONFIRMADA")
            {
                return "La reserva ya está " + estado.ToLower() + ".";
            }
            if (vuelos.Any(v => v.Salida <= ahora || v.estado == "COMPLETADO"))
            {
                return "La reserva tiene un vuelo que ya se realizó.";
            }
            if (estado == "CONFIRMADA" && vuelos.Any(v => v.Salida.AddHours(-HorasMinimasCancelacionPagada) < ahora))
            {
                return "Una reserva pagada se cancela hasta " + HorasMinimasCancelacionPagada + " horas antes de la salida. Acérquese a la administración.";
            }
            if (Asignaciones.Any(a => a.TieneCheckIn))
            {
                return "Un pasajero ya hizo el check-in.";
            }
            return null;
        }

        public static string Codigo(int idSql)
        {
            return "RV" + idSql.ToString("D8");
        }

        // «Reservas por estado»: cuantas reservas, asientos e importe hay en cada estado
        // (las reservas deben venir con sus Asignaciones)
        public static List<(string Estado, int Reservas, int Asientos, decimal Importe)> ResumenPorEstado(IEnumerable<Reserva> reservas)
        {
            return reservas
                .GroupBy(r => r.estado)
                .OrderBy(g => g.Key)
                .Select(g => (g.Key, g.Count(), g.Sum(r => r.Asignaciones.Count), g.Sum(r => r.Asignaciones.Sum(a => a.importeTramo))))
                .ToList();
        }
        // Totales de «Reservas por estado» (reservas, asientos e importe)
        public static (int Reservas, int Asientos, decimal Importe) TotalesResumen(List<(string Estado, int Reservas, int Asientos, decimal Importe)> resumen)
        {
            return (resumen.Sum(r => r.Reservas), resumen.Sum(r => r.Asientos), resumen.Sum(r => r.Importe));
        }

        // ---------- Recorrido del cliente (seleccion en curso) ----------

        // Pasos del flujo de compra
        public static readonly string[] PasosCompra = { "Asientos", "Pasajeros", "Reserva", "Pago" };

        // Datos de los pasajeros de la seleccion en curso (los pone el controlador)
        [BsonIgnore]
        public List<Pasajero> Pasajeros { get; set; } = new();

        // Arma la seleccion con los asientos que llegan del formulario: "pasajero|tramo|numeroAsiento"
        // (se descartan los textos mal formados y los repetidos por pasajero y tramo)
        public static Reserva DesdeAsientos(List<string>? asientos, List<Vuelo> vuelos, int pasajeros)
        {
            var seleccion = new Reserva();
            foreach (var texto in asientos ?? new List<string>())
            {
                var partes = texto.Split('|');
                if (partes.Length == 3 && int.TryParse(partes[0], out var p) && int.TryParse(partes[1], out var t) && int.TryParse(partes[2], out var n)
                    && p >= 1 && p <= pasajeros && t >= 1 && t <= vuelos.Count
                    && !seleccion.Asignaciones.Any(a => a.pasajeroId == p.ToString() && a.vueloId == vuelos[t - 1]._id))
                {
                    seleccion.Asignaciones.Add(new Asignacion { pasajeroId = p.ToString(), vueloId = vuelos[t - 1]._id, numeroAsiento = n });
                }
            }
            return seleccion;
        }

        // Ids de los vuelos de la seleccion, sin repetir
        [BsonIgnore]
        public List<string> VuelosIds => Asignaciones.Select(a => a.vueloId).Distinct().ToList();

        // Pone en cada asiento elegido su vuelo y el importe del tramo
        public void CompletarVuelos(List<Vuelo> vuelos)
        {
            foreach (var a in Asignaciones)
            {
                a.Vuelo = vuelos.FirstOrDefault(v => v._id == a.vueloId);
                a.importeTramo = a.Vuelo?.Precio ?? 0;
            }
        }

        // Pone a cada asiento su pasajero (el pasajeroId de la seleccion es 1, 2, 3...)
        public void CompletarPasajeros(List<Pasajero> pasajeros)
        {
            Pasajeros = pasajeros;
            foreach (var a in Asignaciones)
            {
                a.Pasajero = int.TryParse(a.pasajeroId, out var n) && n >= 1 && n <= pasajeros.Count ? pasajeros[n - 1] : null;
            }
        }

        // Seleccion previa (al volver del paso 2 o si el servidor rechazo un asiento): "pasajero-tramo-asiento,..."
        // Solo se conservan los asientos que siguen libres
        public string SeleccionPreviaTexto(List<Vuelo> vuelos)
        {
            return string.Join(",", Asignaciones
                .Select(a => (p: a.pasajeroId, t: vuelos.FindIndex(v => v._id == a.vueloId) + 1, n: a.numeroAsiento))
                .Where(x => x.t > 0 && vuelos[x.t - 1].Asientos.Any(s => s.Numero == x.n && !s.Ocupado))
                .Select(x => x.p + "-" + x.t + "-" + x.n));
        }

        // ---------- Datos que muestran las vistas ----------

        // Asientos vigentes (pendientes o confirmados)
        [BsonIgnore]
        public List<Asignacion> AsignacionesVigentes => Asignaciones.Where(a => a.estado == "PENDIENTE" || a.estado == "CONFIRMADA").ToList();

        // Asientos que se muestran en el comprobante (sin los liberados)
        [BsonIgnore]
        public List<Asignacion> AsignacionesComprobante => Asignaciones.Where(a => a.estado != "LIBERADA").ToList();

        // Texto del aviso de cancelacion: "el asiento 1D" o "los asientos 1D, 2I"
        [BsonIgnore]
        public string AsientosALiberarTexto
        {
            get
            {
                var codigos = AsignacionesVigentes.Select(a => a.AsientoTexto).Distinct().ToList();
                return (codigos.Count == 1 ? "el asiento " : "los asientos ") + string.Join(", ", codigos);
            }
        }

        // Nombres de los pasajeros, sin repetir
        [BsonIgnore]
        public string PasajerosTexto => string.Join(", ", Asignaciones.Select(a => a.PasajeroTexto).Distinct());

        // Salida del primer tramo y llegada del ultimo: "08:00 – 12:30 (2 tramos)"
        [BsonIgnore]
        public string HorarioViajeTexto => VuelosReserva.Count == 0 ? ""
            : Vuelo.Hora(VuelosReserva.First().frecuencia.horaSalida) + " – " + Vuelo.Hora(VuelosReserva.Last().frecuencia.horaLlegada)
              + " (" + VuelosReserva.Count + (VuelosReserva.Count == 1 ? " tramo)" : " tramos)");

        // Documento del primer pasajero (para abrir el check-in de la reserva)
        [BsonIgnore]
        public string? DocumentoCheckIn => Asignaciones.FirstOrDefault()?.Pasajero?.numeroDocumento;

        // Datos del codigo y del documento del paso 1 del check-in (las mismas reglas que jQuery).
        // Devuelve los errores por campo (vacio si todo esta bien)
        public static Dictionary<string, string> ValidarBusquedaCheckIn(string? codigoReserva, string? documento)
        {
            var errores = new Dictionary<string, string>();
            if (string.IsNullOrWhiteSpace(codigoReserva) || !System.Text.RegularExpressions.Regex.IsMatch(codigoReserva.Trim().ToUpper(), "^RV[0-9]{8}$"))
            {
                errores["codigoReserva"] = "Use el formato RV seguido de 8 dígitos.";
            }
            if (string.IsNullOrWhiteSpace(documento) || documento.Trim().Length < 5 || documento.Trim().Length > 20)
            {
                errores["documento"] = "Ingrese el documento del pasajero (5 a 20 caracteres).";
            }
            return errores;
        }

        // Asientos que pueden hacer el check-in ahora
        public List<Asignacion> AsignacionesElegibles(DateTime ahora)
        {
            return Asignaciones.Where(a => a.MotivoNoCheckIn(this, a.Vuelo, ahora) == null).ToList();
        }

        // Id del primer asiento elegible (lleva la regla jQuery "al menos un pasajero")
        public string? PrimerElegibleId(DateTime ahora)
        {
            return AsignacionesElegibles(ahora).FirstOrDefault()?._id;
        }

        public bool EsElegible(Asignacion asignacion, DateTime ahora)
        {
            return asignacion.MotivoNoCheckIn(this, asignacion.Vuelo, ahora) == null;
        }

        public bool HayElegibles(DateTime ahora)
        {
            return AsignacionesElegibles(ahora).Count > 0;
        }

        // Numero de tramo (1, 2...) del vuelo de un asiento
        public int NumeroTramo(Asignacion asignacion)
        {
            return VuelosReserva.FindIndex(v => v._id == asignacion.vueloId) + 1;
        }

        // Asientos del pasajero n (1, 2, 3...) en la seleccion en curso
        public List<Asignacion> AsignacionesDePasajero(int n)
        {
            return Asignaciones.Where(a => a.pasajeroId == n.ToString()).ToList();
        }

        public string AsientosDePasajeroTexto(int n)
        {
            return string.Join(", ", AsignacionesDePasajero(n).Select(a => a.AsientoTexto));
        }

        public string AsientoDePasajeroTexto(int n, string vueloId)
        {
            return AsignacionesDePasajero(n).FirstOrDefault(a => a.vueloId == vueloId)?.AsientoTexto ?? "—";
        }

        public decimal ImporteDePasajero(int n)
        {
            return AsignacionesDePasajero(n).Sum(a => a.importeTramo);
        }
    }
}
