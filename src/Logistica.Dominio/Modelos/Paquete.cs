using System;

namespace Logistica.Dominio
{
    /// <summary>TDA Paquete: el objeto físico que se envía, identificado por su número de guía.</summary>
    public class Paquete
    {
        /// <summary>Peso máximo que acepta la paquetería por pieza.</summary>
        public const double PesoMaximoKg = 70;

        /// <summary>Divisor estándar de la industria para peso volumétrico (cm³ / 5000 = kg).</summary>
        public const double DivisorVolumetrico = 5000;

        public string NumeroGuia { get; }
        public double PesoKg { get; }
        public double LargoCm { get; }
        public double AnchoCm { get; }
        public double AltoCm { get; }
        public string Descripcion { get; }
        public string CodigoPostalDestino { get; }

        /// <summary>Id del nodo de la red (domicilio) donde se entrega.</summary>
        public string NodoDestinoId { get; }

        public Paquete(string numeroGuia, double pesoKg, double largoCm, double anchoCm, double altoCm,
                       string descripcion, string codigoPostalDestino, string nodoDestinoId)
        {
            if (!GeneradorGuias.EsValida(numeroGuia))
                throw new ArgumentException($"El número de guía '{numeroGuia}' no es válido.", nameof(numeroGuia));
            NumeroGuia = numeroGuia;
            PesoKg = Validaciones.Positivo(pesoKg, nameof(pesoKg), PesoMaximoKg);
            LargoCm = Validaciones.Positivo(largoCm, nameof(largoCm), 300);
            AnchoCm = Validaciones.Positivo(anchoCm, nameof(anchoCm), 300);
            AltoCm = Validaciones.Positivo(altoCm, nameof(altoCm), 300);
            Descripcion = string.IsNullOrWhiteSpace(descripcion) ? "Sin descripción" : descripcion.Trim();
            CodigoPostalDestino = Validaciones.CodigoPostal(codigoPostalDestino);
            NodoDestinoId = Validaciones.Requerido(nodoDestinoId, nameof(nodoDestinoId));
        }

        public double VolumenCm3 => LargoCm * AnchoCm * AltoCm;
        public double PesoVolumetricoKg => VolumenCm3 / DivisorVolumetrico;

        /// <summary>Peso que se cobra: el mayor entre el real y el volumétrico.</summary>
        public double PesoFacturableKg => Math.Max(PesoKg, PesoVolumetricoKg);

        public override string ToString() => $"{NumeroGuia} · {PesoKg:0.##} kg → CP {CodigoPostalDestino}";
    }
}
