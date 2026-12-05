using Microsoft.AspNetCore.Mvc.Rendering;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using MongoDB.Driver;

namespace MoldeMVC_Core.Utilitarios.Services
{
    //******************** Servicio del formulario de busqueda de vuelos ********************
    // Lo usan la pagina de inicio y la busqueda: aeropuertos de origen,
    // destinos alcanzables desde el origen elegido y dias de operacion de cada destino.
    public class ServicioBusqueda
    {
        public const string OrigenInicial = "UIO"; // Valor inicial: Quito

        private readonly AerolineaMongoContext _context;

        public ServicioBusqueda(AerolineaMongoContext context)
        {
            _context = context;
        }

        public async Task<List<Aeropuerto>> AeropuertosActivosAsync()
        {
            return await _context.Aeropuertos
                .Find(a => a.activo)
                .SortBy(a => a.localidad)
                .ToListAsync();
        }

        public async Task<List<Ruta>> RutasActivasAsync()
        {
            return await _context.Rutas
                .Find(r => r.activa)
                .ToListAsync();
        }

        // Llena las listas del formulario (ViewBag.Origenes y ViewBag.Destinos) y los dias de operacion
        public async Task CargarFormularioAsync(dynamic viewBag, string? origen, string? destino)
        {
            var aeropuertos = await AeropuertosActivosAsync();
            var rutas = await RutasActivasAsync();
            origen = string.IsNullOrEmpty(origen) ? OrigenInicial : origen;

            var destinos = Ruta.DestinosDesde(rutas, origen);
            viewBag.Origenes = new SelectList(aeropuertos.Select(a => new { a.codigoIATA, Texto = a.localidad + " (" + a.codigoIATA + ")" }), "codigoIATA", "Texto", origen);
            viewBag.Destinos = new SelectList(destinos.Select(d => new { d.Destino.codigoIATA, Texto = TextoDestino(d.Destino, d.Escala) }), "codigoIATA", "Texto", destino);
            viewBag.DestinosConDias = destinos;
            // Destinos de cada origen: la vista los deja en una lista oculta y jQuery filtra el destino
            // al cambiar el origen (sin pedir datos al servidor)
            viewBag.DestinosPorOrigen = aeropuertos
                .SelectMany(a => Ruta.DestinosDesde(rutas, a.codigoIATA)
                    .Select(d => (Origen: a.codigoIATA, Codigo: d.Destino.codigoIATA, Texto: TextoDestino(d.Destino, d.Escala))))
                .ToList();
            viewBag.OrigenElegido = aeropuertos.FirstOrDefault(a => a.codigoIATA == origen);
        }

        public static string TextoDestino(AeropuertoResumen destino, AeropuertoResumen? escala)
        {
            return destino.localidad + " (" + destino.codigoIATA + ")" + (escala == null ? "" : " · escala en " + escala.localidad);
        }
    }
    //****************************************************************************************
}
