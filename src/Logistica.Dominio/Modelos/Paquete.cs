using System;

namespace Logistica.Dominio
{
    /// <summary>TDA Paquete: el objeto físico que se envía, identificado por su número de guía.</summary>
    /// <remarks>
    /// Los límites de peso, lado y volumen salen de <see cref="ConfiguracionSistema"/>: una pieza que los excede
    /// se rechaza al crearla, así nunca llega a la cola de despacho un paquete que ningún vehículo podría cargar.
    /// </remarks>
    public class Paquete
    {
        /// <summary>Peso máximo que acepta la paquetería por pieza (valor vigente de la configuración).</summary>
        public static double PesoMaximoKg => ConfiguracionSistema.Actual.PesoMaximoPaqueteKg;

        /// <summary>Divisor estándar de la industria para peso volumétrico (cm³ / 5000 = kg).</summary>
        public static double DivisorVolumetrico => ConfiguracionSistema.Actual.DivisorVolumetrico;

        public string NumeroGuia { get; }
        public double PesoKg { get; }
        public double LargoCm { get; }
        public double AnchoCm { get; }
        public double AltoCm { get; }
        public string Descripcion { get; }
        public string CodigoPostalDestino { get; }

        /// <summary>Id del nodo de la red (domicilio) donde se entrega.</summary>
        public string NodoDestinoId { get; }

        /// <summary>Id del almacén desde el que sale el paquete.</summary>
        public string OrigenId { get; }

        public Paquete(string numeroGuia, double pesoKg, double largoCm, double anchoCm, double altoCm,
                       string descripcion, string codigoPostalDestino, string nodoDestinoId, string? origenId = null)
        {
            var cfg = ConfiguracionSistema.Actual;
            if (!GeneradorGuias.EsValida(numeroGuia))
                throw new ArgumentException($"El número de guía '{numeroGuia}' no es válido.", nameof(numeroGuia));
            NumeroGuia = numeroGuia;
            PesoKg = Validaciones.Positivo(pesoKg, nameof(pesoKg), cfg.PesoMaximoPaqueteKg);
            LargoCm = Validaciones.Positivo(largoCm, nameof(largoCm), cfg.LadoMaximoCm);
            AnchoCm = Validaciones.Positivo(anchoCm, nameof(anchoCm), cfg.LadoMaximoCm);
            AltoCm = Validaciones.Positivo(altoCm, nameof(altoCm), cfg.LadoMaximoCm);
            if (VolumenCm3 > cfg.VolumenMaximoPaqueteCm3)
                throw new ArgumentOutOfRangeException(nameof(largoCm),
                    $"El volumen {VolumenCm3:N0} cm³ excede el máximo permitido de {cfg.VolumenMaximoPaqueteCm3:N0} cm³.");
            Descripcion = NormalizarDescripcion(descripcion);
            CodigoPostalDestino = Validaciones.CodigoPostal(codigoPostalDestino);
            NodoDestinoId = Validaciones.Requerido(nodoDestinoId, nameof(nodoDestinoId));
            OrigenId = string.IsNullOrWhiteSpace(origenId) ? cfg.AlmacenPredeterminadoId : origenId.Trim();
        }

        /// <summary>Quita espacios sobrantes y pone un texto por omisión si la descripción viene vacía.</summary>
        public static string NormalizarDescripcion(string? descripcion) =>
            string.IsNullOrWhiteSpace(descripcion) ? "Sin descripción" : descripcion.Trim();

        public double VolumenCm3 => LargoCm * AnchoCm * AltoCm;
        public double PesoVolumetricoKg => VolumenCm3 / DivisorVolumetrico;

        /// <summary>Peso que se cobra: el mayor entre el real y el volumétrico.</summary>
        public double PesoFacturableKg => Math.Max(PesoKg, PesoVolumetricoKg);

        /// <summary>true si la pieza ocupa mucho espacio de bodega (volumen igual o mayor al umbral configurado).</summary>
        public bool EsVoluminoso => VolumenCm3 >= ConfiguracionSistema.Actual.UmbralVolumenPrioritarioCm3;

        /// <summary>true si la pieza es pesada (peso igual o mayor al umbral configurado).</summary>
        public bool EsPesado => PesoKg >= ConfiguracionSistema.Actual.UmbralPesoPrioritarioKg;

        /// <summary>Carga especial: voluminosa o pesada. A igual servicio, sale antes que una pieza ligera.</summary>
        public bool EsCargaEspecial => EsVoluminoso || EsPesado;

        public override string ToString() => $"{NumeroGuia} · {PesoKg:0.##} kg → CP {CodigoPostalDestino}";
    }
}
