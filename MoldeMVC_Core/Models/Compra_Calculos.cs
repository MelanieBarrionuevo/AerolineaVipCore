using System.Globalization;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    // ======================================================================
    // Clase parcial de Compra: CALCULOS de la logica de negocio
    // Propiedades calculadas ([BsonIgnore], no se guardan en MongoDB) y metodos
    // con las reglas que usan los controladores.
    // ======================================================================
    public partial class Compra
    {
        [BsonIgnore]
        public Reserva? Reserva { get; set; }

        [BsonIgnore]
        public string ReservaTexto => Reserva?.codigoReserva ?? "?";

        [BsonIgnore]
        public string Texto => "Compra " + idSql + " · " + ReservaTexto + " · " + ImporteTexto + " (" + estado + ")";

        [BsonIgnore]
        public string ImporteTexto => Catalogo.Dinero(importe) + " " + moneda;

        [BsonIgnore]
        public string FechaTexto => fechaCompra.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

        // Ultimo pago registrado (resultado del pago)
        [BsonIgnore]
        public PagoCompra? UltimoPago => pagos.OrderBy(p => p.fechaPago).LastOrDefault();

        // Pagos por resultado (reporte de compras)
        [BsonIgnore]
        public int PagosAprobados => pagos.Count(p => p.estado == "APROBADO");

        [BsonIgnore]
        public int PagosRechazados => pagos.Count(p => p.estado == "RECHAZADO");

        // "VISA **** 1111" del ultimo pago, o «—»
        [BsonIgnore]
        public string UltimoPagoTexto => UltimoPago == null ? "—" : UltimoPago.marcaTarjeta + " **** " + UltimoPago.ultimosCuatroDigitos;

        // Total de las compras pagadas
        public static decimal TotalPagado(IEnumerable<Compra> compras)
        {
            return compras.Where(c => c.estado == "PAGADA").Sum(c => c.importe);
        }

        // Compra que aun no se guarda (formulario de creacion)
        [BsonIgnore]
        public bool EsNueva => string.IsNullOrEmpty(_id);

        // Pagos y comprobantes en orden de fecha (detalle de la compra)
        [BsonIgnore]
        public List<PagoCompra> PagosOrdenados => pagos.OrderBy(p => p.fechaPago).ToList();

        [BsonIgnore]
        public List<ComprobanteCompra> ComprobantesOrdenados => comprobantes.OrderBy(c => c.fechaEmision).ToList();

        // Los comprobantes se emiten para compras pagadas (confirmacion, factura) o anuladas (nota de credito)
        [BsonIgnore]
        public bool PuedeEmitirComprobante => estado == "PAGADA" || estado == "ANULADA";

        // Tipo que se propone al emitir: nota de credito si la compra esta anulada
        [BsonIgnore]
        public string TipoComprobanteSugerido => estado == "ANULADA" ? "NOTA_CREDITO" : "CONFIRMACION";

        // Importe de una compra: suma de los asientos que ocupa la reserva
        public static decimal TotalReserva(IEnumerable<Asignacion> asignacionesQueOcupan)
        {
            return asignacionesQueOcupan.Sum(a => a.importeTramo);
        }

        // Estados del catalogo a los que puede pasar la compra (todos si es nueva)
        public static List<Catalogo> EstadosElegibles(List<Catalogo> estados, string? estadoActual)
        {
            return estadoActual == null ? estados : estados.Where(e => EstadosPermitidos(estadoActual).Contains(e.codigo)).ToList();
        }

        // Completa un pago simulado: solo se guardan los 4 ultimos digitos de la tarjeta
        public void PrepararPago(PagoCompra pago, string numeroTarjeta, string? codigoReserva)
        {
            var numero = numeroTarjeta.Replace(" ", "");
            pago.importe = importe;
            pago.ultimosCuatroDigitos = numero.Substring(numero.Length - 4);
            pago.nombreTitular = pago.nombreTitular?.Trim().ToUpper();
            pago.codigoOperacion = "SIM-" + (codigoReserva ?? "C" + idSql) + "-" + (pagos.Count + 1).ToString("D2");
            pago.esSimulado = true;
            pago.mensajeResultado = pago.estado == "APROBADO" ? "Pago simulado aprobado." : "Pago simulado rechazado.";
        }

        // Pago que se muestra en el comprobante: el aprobado, o el ultimo registrado
        [BsonIgnore]
        public PagoCompra? PagoComprobante => pagos.FirstOrDefault(p => p.estado == "APROBADO") ?? UltimoPago;

        // Comprobante de la compra con ese numero (null si no existe)
        public ComprobanteCompra? Comprobante(string? numero)
        {
            return comprobantes.FirstOrDefault(c => c.numero == numero);
        }

        // Cliente del comprobante desde AspNetUsers: nombres y apellidos del registro (claims) o el usuario, y el correo
        public static string NombreCliente(Microsoft.AspNetCore.Identity.IdentityUser? usuario, IList<System.Security.Claims.Claim> claims)
        {
            if (usuario == null)
            {
                return "Usuario de la reserva";
            }
            var nombre = (claims.FirstOrDefault(c => c.Type == System.Security.Claims.ClaimTypes.GivenName)?.Value + " " +
                          claims.FirstOrDefault(c => c.Type == System.Security.Claims.ClaimTypes.Surname)?.Value).Trim();
            return (string.IsNullOrEmpty(nombre) ? usuario.UserName : nombre) + " · " + usuario.Email;
        }

        // Comprobante de confirmacion emitido (si existe)
        [BsonIgnore]
        public ComprobanteCompra? ConfirmacionEmitida => comprobantes.FirstOrDefault(c => c.tipo == "CONFIRMACION" && c.estado == "EMITIDO");

        // Nombre del titular de la tarjeta: solo letras y espacios, de 2 a 100
        public static string? ValidarTitular(string? nombre)
        {
            if (string.IsNullOrWhiteSpace(nombre) || !System.Text.RegularExpressions.Regex.IsMatch(nombre.Trim(), "^[A-Za-zÁÉÍÓÚÜÑáéíóúüñ ]{2,100}$"))
            {
                return "Escriba el nombre del titular (solo letras, de 2 a 100).";
            }
            return null;
        }

        // Pago simulado (decision del grupo, documentada): una tarjeta que termina en 0000 se rechaza;
        // cualquier otra tarjeta valida se aprueba. No se consulta ningun banco.
        public static string ResultadoSimulado(string numero)
        {
            return numero.EndsWith("0000") ? "RECHAZADO" : "APROBADO";
        }

        // Vencimiento MM/AA: mes 01-12 y no vencido (vence el ultimo dia del mes)
        public static string? ValidarVencimiento(string? vencimiento, DateTime hoy)
        {
            var m = System.Text.RegularExpressions.Regex.Match(vencimiento ?? "", "^(0[1-9]|1[0-2])/([0-9]{2})$");
            if (!m.Success)
            {
                return "Ingrese el vencimiento como MM/AA (mes 01 a 12).";
            }
            var mes = int.Parse(m.Groups[1].Value);
            var anio = 2000 + int.Parse(m.Groups[2].Value);
            if (anio < hoy.Year || (anio == hoy.Year && mes < hoy.Month))
            {
                return "La tarjeta está vencida.";
            }
            return null;
        }

        // Una compra tiene un solo pago aprobado
        [BsonIgnore]
        public bool TienePagoAprobado => pagos.Any(p => p.estado == "APROBADO");

        public static string[] EstadosPermitidos(string estadoActual)
        {
            return estadoActual switch
            {
                "PENDIENTE" => new[] { "PENDIENTE", "ANULADA" },
                "PAGADA" => new[] { "PAGADA", "ANULADA" },
                _ => new[] { estadoActual }
            };
        }

        // Que comprobante se puede emitir segun el estado de la compra
        public string? MotivoNoEmitir(string tipo)
        {
            if (tipo == "NOTA_CREDITO" && estado != "ANULADA")
            {
                return "La nota de crédito solo se emite para una compra anulada.";
            }
            if (tipo != "NOTA_CREDITO" && estado != "PAGADA")
            {
                return "Este comprobante solo se emite para una compra pagada.";
            }
            if (comprobantes.Any(c => c.tipo == tipo && c.estado == "EMITIDO"))
            {
                return "La compra ya tiene un comprobante de ese tipo emitido.";
            }
            return null;
        }

        // Prefijo del numero segun el tipo de comprobante
        public static string PrefijoComprobante(string tipo)
        {
            return tipo switch
            {
                "CONFIRMACION" => "CNF-",
                "FACTURA" => "ACAD-",
                "NOTA_CREDITO" => "NC-ACAD-",
                _ => "CP-"
            };
        }

        // Numeracion por tipo: CNF-000010, ACAD-000010, NC-ACAD-000002
        public static string SiguienteNumero(IEnumerable<Compra> compras, string tipo)
        {
            var prefijo = PrefijoComprobante(tipo);
            var mayor = compras
                .SelectMany(c => c.comprobantes)
                .Where(c => c.tipo == tipo && c.numero.StartsWith(prefijo))
                .Select(c => int.TryParse(c.numero.Substring(prefijo.Length), out var n) ? n : 0)
                .DefaultIfEmpty(0)
                .Max();
            return prefijo + (mayor + 1).ToString("D6");
        }

        // Valida la tarjeta con el catalogo MarcaTarjeta (longitud, prefijos y codigo de seguridad).
        // Devuelve el mensaje de error o null si es valida.
        public static string? ValidarTarjeta(Catalogo marca, string? numero, string? codigoSeguridad)
        {
            numero = (numero ?? "").Replace(" ", "");
            codigoSeguridad ??= "";
            if (!System.Text.RegularExpressions.Regex.IsMatch(numero, "^[0-9]+$"))
            {
                return "Ingrese el número de tarjeta (solo dígitos).";
            }
            if (marca.longitudNumero != null && numero.Length != marca.longitudNumero)
            {
                return "Una tarjeta " + marca.descripcion + " tiene " + marca.longitudNumero + " dígitos.";
            }
            if (!System.Text.RegularExpressions.Regex.IsMatch(codigoSeguridad, "^[0-9]+$") ||
                (marca.longitudCodigoSeguridad != null && codigoSeguridad.Length != marca.longitudCodigoSeguridad))
            {
                return "El código de seguridad de " + marca.descripcion + " tiene " + marca.longitudCodigoSeguridad + " dígitos.";
            }
            if (!string.IsNullOrWhiteSpace(marca.prefijosReferencia) && !CumplePrefijo(numero, marca.prefijosReferencia))
            {
                return "El número no corresponde a una tarjeta " + marca.descripcion + " (empieza con " + marca.prefijosReferencia + ").";
            }
            return null;
        }

        // prefijos: "4" o "51-55, 2221-2720" o "36, 38, 300-305"
        private static bool CumplePrefijo(string numero, string prefijos)
        {
            foreach (var parte in prefijos.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            {
                var rango = parte.Split('-');
                var desde = rango[0];
                var hasta = rango.Length > 1 ? rango[1] : rango[0];
                if (numero.Length < desde.Length)
                {
                    continue;
                }
                var inicio = long.Parse(numero.Substring(0, desde.Length));
                if (inicio >= long.Parse(desde) && inicio <= long.Parse(hasta))
                {
                    return true;
                }
            }
            return false;
        }
    }

    // ======================================================================
    // Pago embebido: CALCULOS para mostrarlo
    // ======================================================================
    public partial class PagoCompra
    {
        [BsonIgnore]
        public string FechaTexto => fechaPago.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

        // "VISA ···· 1111" (detalle de la compra)
        [BsonIgnore]
        public string TarjetaCortaTexto => marcaTarjeta + " ···· " + ultimosCuatroDigitos;

        // "VISA **** 1111 · OP-000123" (comprobante)
        [BsonIgnore]
        public string TarjetaTexto => marcaTarjeta + " **** " + ultimosCuatroDigitos + " · " + codigoOperacion;

        // "tarjeta credito · VISA **** 1111"
        [BsonIgnore]
        public string MetodoTexto => metodoPago.Replace("_", " ").ToLower() + " · " + marcaTarjeta + " **** " + ultimosCuatroDigitos;
    }

    // ======================================================================
    // Comprobante embebido: CALCULOS para mostrarlo
    // ======================================================================
    public partial class ComprobanteCompra
    {
        [BsonIgnore]
        public string TipoTexto => TipoTextoDe(tipo);

        [BsonIgnore]
        public string FechaTexto => fechaEmision.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

        [BsonIgnore]
        public string FechaHoraTexto => fechaEmision.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

        // La confirmacion no lleva importe en la lista (se muestra «—»)
        [BsonIgnore]
        public bool MuestraImporte => tipo != "CONFIRMACION";

        public static string TipoTextoDe(string tipo)
        {
            return tipo switch
            {
                "CONFIRMACION" => "Confirmación",
                "FACTURA" => "Comprobante de venta académico",
                "NOTA_CREDITO" => "Nota de crédito",
                _ => tipo
            };
        }
    }
}
