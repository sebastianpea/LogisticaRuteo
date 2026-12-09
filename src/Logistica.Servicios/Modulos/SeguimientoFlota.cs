using System;
using Logistica.Dominio;
using Logistica.Estructuras;

namespace Logistica.Servicios
{
    /// <summary>Qué está haciendo un vehículo que va en ruta.</summary>
    public enum FaseRecorrido
    {
        /// <summary>Recorre su ruta de reparto entregando paquetes.</summary>
        Reparto,
        /// <summary>Se desvió hacia un almacén para recargar.</summary>
        HaciaAlmacen,
        /// <summary>Llegó al almacén y espera cargar más pedidos o reanudar.</summary>
        RecargandoEnAlmacen
    }

    /// <summary>
    /// Avance de un vehículo sobre la ruta que está recorriendo: la hoja vigente, el nodo donde va
    /// (índice dentro de <see cref="HojaDeRuta.Paradas"/>) y la fase del recorrido.
    /// </summary>
    public sealed class SeguimientoRuta
    {
        public string Placa { get; }
        public HojaDeRuta Ruta { get; }
        public int Indice { get; internal set; }
        public FaseRecorrido Fase { get; internal set; }

        /// <summary>Almacén hacia el que va (o en el que está) cuando se desvió a recargar.</summary>
        public string AlmacenDeRecarga { get; }

        internal SeguimientoRuta(string placa, HojaDeRuta ruta, int indice, FaseRecorrido fase, string almacenDeRecarga = "")
        {
            Placa = placa; Ruta = ruta; Indice = indice; Fase = fase; AlmacenDeRecarga = almacenDeRecarga;
        }

        public int TotalNodos => Ruta.Paradas.Cantidad;
        public bool EnElFinal => Indice >= TotalNodos - 1;
        public NodoDistribucion NodoActual => Ruta.Paradas[Indice];
        public NodoDistribucion? NodoSiguiente => EnElFinal ? null : Ruta.Paradas[Indice + 1];

        /// <summary>Kilómetros recorridos sobre esta ruta.</summary>
        public double KmRecorridos => Indice == 0 ? 0 : Ruta.Tramos[Indice - 1].AcumuladoKm;
        public double KmRestantes => Math.Max(0, Ruta.DistanciaTotalKm - KmRecorridos);
        public double PorcentajeAvance => Ruta.DistanciaTotalKm <= 0 ? 100 : KmRecorridos / Ruta.DistanciaTotalKm * 100;
    }

    /// <summary>Respuesta a «¿este vehículo puede hacer envíos ahora?» con el motivo.</summary>
    public sealed class DisponibilidadEnvio
    {
        public bool Acepta { get; }
        public string Motivo { get; }
        public DisponibilidadEnvio(bool acepta, string motivo) { Acepta = acepta; Motivo = motivo; }
    }
}
