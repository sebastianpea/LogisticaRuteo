using System;

namespace Logistica.Dominio
{
    /// <summary>
    /// Datos fijos del sistema (límites, umbrales, tamaños de prueba). Antes estaban repartidos como "números mágicos"
    /// dentro del código; ahora viven aquí y se pueden cambiar sin recompilar con <c>config/logistica.config.json</c>.
    /// </summary>
    /// <remarks>
    /// Los valores por omisión son los que usa el reporte. <see cref="Actual"/> es la configuración vigente;
    /// <see cref="Establecer"/> la reemplaza después de validarla.
    /// </remarks>
    public sealed class ConfiguracionSistema
    {
        // ---- Empresa ----
        public string NombreEmpresa { get; set; } = "Paquetería Cenzontle Logística";
        /// <summary>Almacén donde nacen los pedidos cuando no se indica otro.</summary>
        public string AlmacenPredeterminadoId { get; set; } = "ALM-01";

        // ---- Límites del paquete ----
        /// <summary>Peso máximo que acepta la paquetería por pieza.</summary>
        public double PesoMaximoPaqueteKg { get; set; } = 70;
        /// <summary>Lado máximo (largo, ancho o alto) de una pieza.</summary>
        public double LadoMaximoCm { get; set; } = 300;
        /// <summary>Volumen máximo de una pieza (1.5 m³).</summary>
        public double VolumenMaximoPaqueteCm3 { get; set; } = 1_500_000;
        /// <summary>Divisor estándar de la industria para peso volumétrico (cm³ / 5000 = kg).</summary>
        public double DivisorVolumetrico { get; set; } = 5000;

        // ---- Prioridad por carga especial (dentro del mismo tipo de servicio) ----
        /// <summary>Una pieza con este peso o más se despacha antes que una ligera del mismo servicio.</summary>
        public double UmbralPesoPrioritarioKg { get; set; } = 30;
        /// <summary>Una pieza con este volumen o más ocupa mucho espacio en bodega y sale antes (0.25 m³).</summary>
        public double UmbralVolumenPrioritarioCm3 { get; set; } = 250_000;

        // ---- Flota y rutas ----
        public double VelocidadPromedioKmH { get; set; } = 30;
        public double DistanciaMaximaTramoKm { get; set; } = 1000;
        public double CapacidadMaximaVehiculoKg { get; set; } = 30_000;
        /// <summary>Por debajo de este porcentaje de ocupación la interfaz pide confirmar antes de que un camión salga.</summary>
        public double OcupacionRecomendadaSalidaPct { get; set; } = 30;

        // ---- Pedidos ----
        public int CapacidadBufferEstatico { get; set; } = 50;
        /// <summary>true = no se registra un pedido idéntico a otro que sigue activo (se conserva solo uno).</summary>
        public bool BloquearPedidosDuplicados { get; set; } = true;
        public int PedidosDemoIniciales { get; set; } = 30;
        public int SemillaDatos { get; set; } = 2026;

        // ---- Banco de pruebas ----
        public int[] TamanosBenchmark { get; set; } = { 10_000, 50_000, 100_000 };
        public int RepeticionesBenchmark { get; set; } = 5;
        public int ConsultasBusqueda { get; set; } = 2_000;

        // ---- Instancia vigente ----
        public static ConfiguracionSistema Actual { get; private set; } = new ConfiguracionSistema();

        /// <exception cref="ArgumentException">Si algún valor es inválido (por ejemplo, un límite negativo).</exception>
        public static void Establecer(ConfiguracionSistema configuracion)
        {
            if (configuracion == null) throw new ArgumentNullException(nameof(configuracion));
            configuracion.Validar();
            Actual = configuracion;
        }

        public static void RestablecerValoresPorOmision() => Actual = new ConfiguracionSistema();

        public void Validar()
        {
            Positivo(PesoMaximoPaqueteKg, nameof(PesoMaximoPaqueteKg));
            Positivo(LadoMaximoCm, nameof(LadoMaximoCm));
            Positivo(VolumenMaximoPaqueteCm3, nameof(VolumenMaximoPaqueteCm3));
            Positivo(DivisorVolumetrico, nameof(DivisorVolumetrico));
            Positivo(UmbralPesoPrioritarioKg, nameof(UmbralPesoPrioritarioKg));
            Positivo(UmbralVolumenPrioritarioCm3, nameof(UmbralVolumenPrioritarioCm3));
            Positivo(VelocidadPromedioKmH, nameof(VelocidadPromedioKmH));
            Positivo(DistanciaMaximaTramoKm, nameof(DistanciaMaximaTramoKm));
            Positivo(CapacidadMaximaVehiculoKg, nameof(CapacidadMaximaVehiculoKg));
            if (OcupacionRecomendadaSalidaPct < 0 || OcupacionRecomendadaSalidaPct > 100)
                throw new ArgumentException($"{nameof(OcupacionRecomendadaSalidaPct)} debe estar entre 0 y 100.");
            if (CapacidadBufferEstatico < 1) throw new ArgumentException($"{nameof(CapacidadBufferEstatico)} debe ser al menos 1.");
            if (RepeticionesBenchmark < 1) throw new ArgumentException($"{nameof(RepeticionesBenchmark)} debe ser al menos 1.");
            if (ConsultasBusqueda < 1) throw new ArgumentException($"{nameof(ConsultasBusqueda)} debe ser al menos 1.");
            if (TamanosBenchmark == null || TamanosBenchmark.Length == 0)
                throw new ArgumentException($"{nameof(TamanosBenchmark)} no puede estar vacío.");
            foreach (int n in TamanosBenchmark)
                if (n < 1) throw new ArgumentException($"{nameof(TamanosBenchmark)} solo admite tamaños positivos.");
            if (string.IsNullOrWhiteSpace(AlmacenPredeterminadoId))
                throw new ArgumentException($"{nameof(AlmacenPredeterminadoId)} es obligatorio.");
        }

        private static void Positivo(double valor, string campo)
        {
            if (double.IsNaN(valor) || double.IsInfinity(valor) || valor <= 0)
                throw new ArgumentException($"{campo} debe ser un número mayor que 0.");
        }
    }
}
