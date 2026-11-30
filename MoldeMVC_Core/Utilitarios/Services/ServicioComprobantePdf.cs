using System.Globalization;
using System.Text;
using MoldeMVC_Core.Models;

namespace MoldeMVC_Core.Utilitarios.Services
{
    // Pantalla 16: PDF del comprobante ACADEMICO con los datos guardados (compra, pago, asientos y emisor).
    // Sin paquetes: el PDF se escribe a mano (es un formato de texto) con las fuentes estandar
    // Helvetica y Helvetica-Bold, que todo lector de PDF ya trae. Hoja A4 = 595 x 842 puntos.
    public class ServicioComprobantePdf
    {
        private const float Ancho = 595, Alto = 842, Margen = 40;

        public Task<byte[]> GenerarAsync(Reserva reserva, ComprobanteCompra comprobante, DatosEmisor? emisor, string cliente)
        {
            // RT-09: se arma fuera del hilo de la peticion
            return Task.Run(() => Generar(reserva, comprobante, emisor, cliente));
        }

        private static byte[] Generar(Reserva reserva, ComprobanteCompra comprobante, DatosEmisor? emisor, string cliente)
        {
            var compra = reserva.CompraDatos!;
            var pago = compra.pagos.FirstOrDefault(p => p.estado == "APROBADO") ?? compra.UltimoPago;
            var asientos = reserva.Asignaciones.Where(a => a.estado != "LIBERADA").ToList();
            var hoja = new Hoja();

            // Encabezado: emisor a la izquierda, tipo y numero a la derecha
            float y = Alto - Margen - 14;
            hoja.Texto(Margen, y, emisor?.nombreComercial ?? "Aerolínea VIP", 16, true, Hoja.Azul);
            hoja.TextoDerecha(Ancho - Margen, y, comprobante.TipoTexto, 11, true, Hoja.Dorado);
            y -= 16;
            if (emisor != null)
            {
                hoja.Texto(Margen, y, "Identificación: " + emisor.identificacion, 9);
                hoja.Texto(Margen, y - 12, emisor.direccion, 9);
            }
            hoja.TextoDerecha(Ancho - Margen, y, "N.º " + comprobante.numero, 9);
            hoja.TextoDerecha(Ancho - Margen, y - 12, "Emisión: " + comprobante.fechaEmision.ToString("dd/MM/yyyy HH:mm"), 9);
            hoja.TextoDerecha(Ancho - Margen, y - 24, "Estado: " + comprobante.estado, 9);
            y -= 40;
            hoja.Linea(Margen, y, Ancho - Margen, y);
            y -= 20;

            // Datos de la operacion
            hoja.Dato(Margen, y, "Cliente: ", cliente); y -= 15;
            hoja.Dato(Margen, y, "Reserva: ", reserva.codigoReserva ?? ""); y -= 15;
            if (pago != null)
            {
                hoja.Dato(Margen, y, "Pago: ", pago.marcaTarjeta + " **** " + pago.ultimosCuatroDigitos + " · " + pago.codigoOperacion); y -= 15;
            }
            y -= 10;

            // Tabla de asientos: x de inicio de cada columna (la ultima se alinea a la derecha)
            var titulos = new[] { "Pasajero", "Vuelo", "Ruta", "Fecha", "Asiento", "Importe" };
            var x = new float[] { Margen + 4, 200, 265, 395, 460, Ancho - Margen - 4 };
            void Cabecera()
            {
                hoja.Rectangulo(Margen, y - 6, Ancho - 2 * Margen, 20, Hoja.Azul);
                for (var i = 0; i < titulos.Length; i++)
                {
                    if (i == titulos.Length - 1) hoja.TextoDerecha(x[i], y, titulos[i], 9, true, Hoja.Blanco);
                    else hoja.Texto(x[i], y, titulos[i], 9, true, Hoja.Blanco);
                }
                y -= 22;
            }
            Cabecera();
            foreach (var a in asientos)
            {
                if (y < Margen + 90)
                {
                    hoja.NuevaPagina();
                    y = Alto - Margen - 14;
                    Cabecera();
                }
                hoja.Texto(x[0], y, Hoja.Cortar(a.PasajeroTexto, 30), 9);
                hoja.Texto(x[1], y, a.Vuelo?.Codigo ?? "", 9);
                hoja.Texto(x[2], y, a.Vuelo == null ? "" : Hoja.Cortar(a.Vuelo.ruta.origen.localidad + " → " + a.Vuelo.ruta.destino.localidad, 26), 9);
                hoja.Texto(x[3], y, a.Vuelo?.FechaTexto ?? "", 9);
                hoja.Texto(x[4], y, a.AsientoTexto, 9);
                hoja.TextoDerecha(x[5], y, a.ImporteTexto, 9);
                hoja.Linea(Margen, y - 6, Ancho - Margen, y - 6, 0.85f);
                y -= 20;
            }
            y -= 6;
            hoja.TextoDerecha(Ancho - Margen - 4, y, "Total: " + compra.ImporteTexto, 12, true);
            y -= 30;

            // Leyenda academica en un recuadro gris
            var leyenda = string.IsNullOrWhiteSpace(emisor?.leyendaComprobante) ? DatosEmisor.LeyendaPredeterminada : emisor!.leyendaComprobante;
            var lineas = Hoja.Partir(leyenda, 125);
            hoja.Rectangulo(Margen, y - 12 * lineas.Count + 4, Ancho - 2 * Margen, 12 * lineas.Count + 10, Hoja.GrisClaro);
            foreach (var l in lineas)
            {
                hoja.Texto(Margen + 8, y, l, 8.5f);
                y -= 12;
            }
            return hoja.Pdf();
        }

        // ======================================================================
        // Escritor minimo de PDF: texto, rectangulos y lineas sobre una o mas paginas
        // ======================================================================
        private class Hoja
        {
            public const string Azul = "0.043 0.145 0.271", Dorado = "0.690 0.553 0.180", Blanco = "1 1 1",
                                GrisClaro = "0.933 0.949 0.969", Negro = "0 0 0";
            private readonly List<StringBuilder> _paginas = new() { new StringBuilder() };
            private StringBuilder Actual => _paginas[^1];

            public void NuevaPagina() => _paginas.Add(new StringBuilder());

            public void Texto(float x, float y, string texto, float tamano, bool negrita = false, string color = Negro)
            {
                Actual.Append($"BT {color} rg /{(negrita ? "F2" : "F1")} {N(tamano)} Tf {N(x)} {N(y)} Td ({Escapar(texto)}) Tj ET\n");
            }

            public void TextoDerecha(float xDerecha, float y, string texto, float tamano, bool negrita = false, string color = Negro)
            {
                Texto(xDerecha - AnchoTexto(texto, tamano, negrita), y, texto, tamano, negrita, color);
            }

            // "Cliente: " en negrita y el valor normal a continuacion
            public void Dato(float x, float y, string etiqueta, string valor)
            {
                Texto(x, y, etiqueta, 10, true);
                Texto(x + AnchoTexto(etiqueta, 10, true), y, valor, 10);
            }

            public void Rectangulo(float x, float y, float ancho, float alto, string color)
            {
                Actual.Append($"{color} rg {N(x)} {N(y)} {N(ancho)} {N(alto)} re f\n");
            }

            public void Linea(float x1, float y1, float x2, float y2, float gris = 0.6f)
            {
                Actual.Append($"{N(gris)} G 0.5 w {N(x1)} {N(y1)} m {N(x2)} {N(y2)} l S\n");
            }

            public static string Cortar(string texto, int maximo) => texto.Length <= maximo ? texto : texto.Substring(0, maximo - 1) + "…";

            public static List<string> Partir(string texto, int maximo)
            {
                var lineas = new List<string>();
                var linea = "";
                foreach (var palabra in texto.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                {
                    if (linea.Length + palabra.Length + 1 > maximo && linea.Length > 0)
                    {
                        lineas.Add(linea);
                        linea = "";
                    }
                    linea = linea.Length == 0 ? palabra : linea + " " + palabra;
                }
                if (linea.Length > 0) lineas.Add(linea);
                return lineas;
            }

            // Arma el archivo: catalogo, paginas, fuentes, contenidos y la tabla xref con la posicion de cada objeto
            public byte[] Pdf()
            {
                var objetos = new List<string>();
                var n = _paginas.Count;
                // 1 catalogo, 2 arbol de paginas, 3 y 4 fuentes, luego (pagina, contenido) por cada pagina
                var hijos = string.Join(" ", Enumerable.Range(0, n).Select(i => (5 + 2 * i) + " 0 R"));
                objetos.Add("<< /Type /Catalog /Pages 2 0 R >>");
                objetos.Add($"<< /Type /Pages /Kids [{hijos}] /Count {n} >>");
                objetos.Add("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>");
                objetos.Add("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>");
                for (var i = 0; i < n; i++)
                {
                    var contenido = _paginas[i].ToString();
                    objetos.Add($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {N(Ancho)} {N(Alto)}] " +
                                $"/Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> /Contents {6 + 2 * i} 0 R >>");
                    objetos.Add($"<< /Length {Encoding.ASCII.GetByteCount(contenido)} >>\nstream\n{contenido}endstream");
                }

                var pdf = new StringBuilder("%PDF-1.4\n");
                var posiciones = new List<int>();
                for (var i = 0; i < objetos.Count; i++)
                {
                    posiciones.Add(pdf.Length); // todo es ASCII: 1 caracter = 1 byte
                    pdf.Append($"{i + 1} 0 obj\n{objetos[i]}\nendobj\n");
                }
                var inicioXref = pdf.Length;
                pdf.Append($"xref\n0 {objetos.Count + 1}\n0000000000 65535 f \n");
                foreach (var p in posiciones) pdf.Append(p.ToString("D10") + " 00000 n \n");
                pdf.Append($"trailer\n<< /Size {objetos.Count + 1} /Root 1 0 R >>\nstartxref\n{inicioXref}\n%%EOF\n");
                return Encoding.ASCII.GetBytes(pdf.ToString());
            }

            private static string N(float valor) => valor.ToString("0.###", CultureInfo.InvariantCulture);

            // Texto en WinAnsi: tildes y ñ con su codigo octal (\341 = á); ( ) \ se escapan
            private static string Escapar(string texto)
            {
                var sb = new StringBuilder();
                foreach (var c in Normalizar(texto))
                {
                    if (c == '(' || c == ')' || c == '\\') sb.Append('\\').Append(c);
                    else if (c < 128) sb.Append(c);
                    else sb.Append('\\').Append(Convert.ToString(CodigoWinAnsi(c), 8));
                }
                return sb.ToString();
            }

            // Caracteres que no existen en WinAnsi se cambian por otros parecidos
            private static string Normalizar(string texto) => texto.Replace("→", "->");

            private static int CodigoWinAnsi(char c) => c switch
            {
                '—' => 0x97,
                '–' => 0x96,
                '…' => 0x85,
                '€' => 0x80,
                '“' => 0x93,
                '”' => 0x94,
                '‘' => 0x91,
                '’' => 0x92,
                _ => c <= 0xFF ? c : '?'
            };

            // Ancho aproximado del texto (anchos de Helvetica en milesimas del tamano), para alinear a la derecha
            private static float AnchoTexto(string texto, float tamano, bool negrita)
            {
                float total = 0;
                foreach (var c in Normalizar(texto))
                {
                    total += c switch
                    {
                        >= '0' and <= '9' => 556,
                        ' ' or '.' or ',' or ':' or 'i' or 'l' or 'I' or 'j' or 't' or 'f' or '/' => 278,
                        '*' or '-' or 'r' => 333,
                        'm' => 833,
                        'w' => 722,
                        'M' or 'W' => 900,
                        >= 'A' and <= 'Z' => 690,
                        _ => 556
                    };
                }
                return total * tamano / 1000 * (negrita ? 1.1f : 1f);
            }
        }
    }
}
