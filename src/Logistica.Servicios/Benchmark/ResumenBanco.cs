using System;
using System.Globalization;
using Logistica.Estructuras;

namespace Logistica.Servicios
{
    /// <summary>Qué columna medida se compara en una tabla comparativa.</summary>
    public enum MetricaBanco
    {
        TiempoMs,
        CpuMs,
        Comparaciones,
        /// <summary>Memoria auxiliar reservada por un ordenamiento, o toda la reservada al construir una estructura.</summary>
        BytesAuxiliares,
        /// <summary>Memoria que la estructura retiene al terminar de construirse.</summary>
        Bytes
    }

    /// <summary>Tabla lista para mostrar: títulos de columna y renglones de texto ya formateados.</summary>
    public sealed class TablaResumen
    {
        public string Titulo { get; }
        public string[] Columnas { get; }
        public ArregloDinamico<string[]> Filas { get; } = new ArregloDinamico<string[]>();

        public TablaResumen(string titulo, string[] columnas)
        {
            Titulo = titulo;
            Columnas = columnas;
        }
    }

    /// <summary>
    /// Arma las tablas comparativas del banco de pruebas a partir de las mediciones: algoritmo contra tamaño, crecimiento
    /// observado contra el esperado, tiempo contra espacio y ganadores por prueba. La interfaz solo las muestra.
    /// </summary>
    public static class ResumenBanco
    {
        /// <summary>Tamaños (n) que aparecen en las mediciones, de menor a mayor.</summary>
        public static ArregloDinamico<int> TamanosPresentes(ArregloDinamico<ResultadoMedicion> resultados)
        {
            var tamanos = new ArregloDinamico<int>();
            foreach (var r in resultados) if (tamanos.BuscarIndice(x => x == r.N) < 0) tamanos.Agregar(r.N);
            var arreglo = tamanos.ACopiaArreglo();
            Logistica.Algoritmos.Ordenamientos.Insercion(arreglo, (a, b) => a.CompareTo(b));
            var salida = new ArregloDinamico<int>(Math.Max(1, arreglo.Length));
            foreach (int n in arreglo) salida.Agregar(n);
            return salida;
        }

        /// <summary>
        /// Algoritmos (renglones) contra tamaños (columnas) para una prueba y una métrica. Si hay al menos dos tamaños agrega
        /// "Crecimiento" (último / primero) y "Esperado" según la complejidad teórica, para comprobar el análisis O(·).
        /// </summary>
        public static TablaResumen Comparativa(ArregloDinamico<ResultadoMedicion> resultados, string prueba, MetricaBanco metrica,
                                               string? criterio = null, IFormatProvider? cultura = null)
        {
            cultura ??= CultureInfo.CurrentCulture;
            var tamanos = new ArregloDinamico<int>();
            foreach (var r in resultados)
                if (Aplica(r, prueba, criterio) && tamanos.BuscarIndice(x => x == r.N) < 0) tamanos.Agregar(r.N);
            var ordenados = tamanos.ACopiaArreglo();
            Logistica.Algoritmos.Ordenamientos.Insercion(ordenados, (a, b) => a.CompareTo(b));

            bool conCrecimiento = ordenados.Length >= 2 && metrica != MetricaBanco.Bytes && metrica != MetricaBanco.BytesAuxiliares;
            var columnas = new ArregloDinamico<string>();
            columnas.Agregar("Algoritmo");
            foreach (int n in ordenados) columnas.Agregar("n = " + n.ToString("N0", cultura));
            if (conCrecimiento) { columnas.Agregar("Crecimiento"); columnas.Agregar("Esperado"); }
            bool esMemoria = metrica == MetricaBanco.Bytes || metrica == MetricaBanco.BytesAuxiliares;
            columnas.Agregar(esMemoria ? "Espacio teórico" : "Complejidad");

            string titulo = $"{prueba}{(criterio != null ? " por " + criterio : "")}: {NombreMetrica(metrica)}";
            var tabla = new TablaResumen(titulo, columnas.ACopiaArreglo());

            var algoritmos = new ArregloDinamico<string>();
            foreach (var r in resultados)
                if (Aplica(r, prueba, criterio) && algoritmos.BuscarIndice(a => a == r.Algoritmo) < 0) algoritmos.Agregar(r.Algoritmo);

            foreach (var algoritmo in algoritmos)
            {
                var fila = new ArregloDinamico<string>();
                fila.Agregar(algoritmo);
                double? primero = null, ultimo = null;
                string complejidad = "";
                foreach (int n in ordenados)
                {
                    bool hay = false;
                    foreach (var r in resultados)
                    {
                        if (!Aplica(r, prueba, criterio) || r.Algoritmo != algoritmo || r.N != n) continue;
                        double valor = Valor(r, metrica);
                        fila.Agregar(Formato(valor, metrica, cultura));
                        primero ??= valor;
                        ultimo = valor;
                        if (complejidad.Length == 0) complejidad = esMemoria && r.EspacioTeorico.Length > 0 ? r.EspacioTeorico : r.Complejidad;
                        hay = true;
                        break;
                    }
                    if (!hay) fila.Agregar("—");
                }
                if (conCrecimiento)
                {
                    bool medible = primero.HasValue && primero.Value > 0 && ultimo.HasValue && ordenados.Length >= 2;
                    fila.Agregar(medible ? "×" + (ultimo!.Value / primero!.Value).ToString("N1", cultura) : "—");
                    double? esperado = FactorEsperado(complejidad, ordenados[0], ordenados[ordenados.Length - 1]);
                    fila.Agregar(esperado.HasValue ? "×" + esperado.Value.ToString("N1", cultura) : "—");
                }
                fila.Agregar(complejidad.Length == 0 ? "—" : complejidad);
                tabla.Filas.Agregar(fila.ACopiaArreglo());
            }
            return tabla;
        }

        /// <summary>
        /// Tiempo contra espacio para los ordenamientos con el mayor n medido (criterio Peso): cuánto tarda, cuánta memoria
        /// extra pide, si es estable y un veredicto que señala el sacrificio de cada algoritmo.
        /// </summary>
        public static TablaResumen TiempoVsEspacio(ArregloDinamico<ResultadoMedicion> resultados, IFormatProvider? cultura = null)
        {
            cultura ??= CultureInfo.CurrentCulture;
            int nMayor = 0;
            foreach (var r in resultados) if (r.Prueba == "Ordenamiento" && r.Criterio == "Peso" && r.N > nMayor) nMayor = r.N;

            var tabla = new TablaResumen($"Tiempo contra espacio (ordenar {nMayor:N0} paquetes por peso)",
                new[] { "Algoritmo", "Tiempo ms", "Memoria auxiliar", "Espacio teórico", "Estable", "Veredicto" });
            if (nMayor == 0) return tabla;

            double minimoTiempo = double.MaxValue;
            foreach (var r in resultados)
                if (r.Prueba == "Ordenamiento" && r.Criterio == "Peso" && r.N == nMayor && r.TiempoMs < minimoTiempo) minimoTiempo = r.TiempoMs;

            foreach (var r in resultados)
            {
                if (r.Prueba != "Ordenamiento" || r.Criterio != "Peso" || r.N != nMayor) continue;
                bool rapido = r.TiempoMs <= minimoTiempo * FactorRapido;
                bool lento = r.TiempoMs >= minimoTiempo * FactorLento;
                bool memoriaExtra = r.BytesAuxiliares >= UmbralMemoriaExtraBytes;
                string veredicto = lento ? (memoriaExtra ? "Lento y además usa memoria" : "Ahorra memoria, pero sacrifica velocidad")
                    : rapido ? (memoriaExtra ? $"Rápido, pero compra la velocidad con memoria extra ({r.EspacioTeorico})" : "Rápido y sin memoria extra")
                    : "Equilibrado";
                tabla.Filas.Agregar(new[]
                {
                    r.Algoritmo, r.TiempoMs.ToString("N2", cultura), FormatoBytes(r.BytesAuxiliares, cultura),
                    r.EspacioTeorico, r.Estable ? "Sí" : "No", veredicto
                });
            }
            return tabla;
        }

        /// <summary>Para cada prueba y tamaño: quién fue más rápido y quién usó menos memoria.</summary>
        public static TablaResumen Ganadores(ArregloDinamico<ResultadoMedicion> resultados, IFormatProvider? cultura = null)
        {
            cultura ??= CultureInfo.CurrentCulture;
            var tabla = new TablaResumen("Ganadores por prueba",
                new[] { "Prueba", "n", "Más rápido", "Tiempo ms", "Menor memoria", "Memoria" });
            foreach (var prueba in new[] { "Ordenamiento", "Búsqueda", "Estructuras", "Memoria" })
            {
                foreach (int n in TamanosPresentes(resultados))
                {
                    ResultadoMedicion? rapido = null, ligero = null;
                    foreach (var r in resultados)
                    {
                        if (r.Prueba != prueba || r.N != n) continue;
                        if (prueba == "Ordenamiento" && r.Criterio != "Peso") continue; // un solo criterio para que sea comparable
                        if (rapido == null || r.TiempoMs < rapido.TiempoMs) rapido = r;
                        long mem = MemoriaDe(r);
                        if (ligero == null || mem < MemoriaDe(ligero)) ligero = r;
                    }
                    if (rapido == null || ligero == null) continue;
                    bool sinMemoria = prueba == "Búsqueda";   // una búsqueda no construye nada: no hay memoria que comparar
                    tabla.Filas.Agregar(new[]
                    {
                        NombrePrueba(prueba), n.ToString("N0", cultura), rapido.Algoritmo, rapido.TiempoMs.ToString("N3", cultura),
                        sinMemoria ? "—" : ligero.Algoritmo, sinMemoria ? "—" : FormatoBytes(MemoriaDe(ligero), cultura)
                    });
                }
            }
            return tabla;
        }

        // ---------------- utilidades ----------------

        /// <summary>Un algoritmo se considera "rápido" si tarda a lo sumo este múltiplo del mejor.</summary>
        private const double FactorRapido = 2.0;
        /// <summary>…y "lento" si tarda al menos este múltiplo.</summary>
        private const double FactorLento = 5.0;
        /// <summary>Menos de 64 KB de reserva se considera ruido (pila, delegados), no memoria extra real.</summary>
        private const long UmbralMemoriaExtraBytes = 64 * 1024;

        private static string NombrePrueba(string prueba) => prueba == "Memoria" ? "Construcción de índices" : prueba;

        private static bool Aplica(ResultadoMedicion r, string prueba, string? criterio) =>
            r.Prueba == prueba && (criterio == null || r.Criterio == criterio);

        private static long MemoriaDe(ResultadoMedicion r) =>
            r.Prueba == "Ordenamiento" ? r.BytesAuxiliares : r.Prueba == "Búsqueda" ? 0 : r.Bytes;

        private static double Valor(ResultadoMedicion r, MetricaBanco m) => m switch
        {
            MetricaBanco.TiempoMs => r.TiempoMs,
            MetricaBanco.CpuMs => r.CpuMs,
            MetricaBanco.Comparaciones => r.Comparaciones,
            MetricaBanco.BytesAuxiliares => r.BytesAuxiliares,
            _ => r.Bytes
        };

        private static string NombreMetrica(MetricaBanco m) => m switch
        {
            MetricaBanco.TiempoMs => "tiempo (ms)",
            MetricaBanco.CpuMs => "CPU (ms)",
            MetricaBanco.Comparaciones => "comparaciones",
            MetricaBanco.BytesAuxiliares => "memoria reservada",
            _ => "memoria retenida"
        };

        private static string Formato(double valor, MetricaBanco m, IFormatProvider cultura) => m switch
        {
            MetricaBanco.Bytes or MetricaBanco.BytesAuxiliares => FormatoBytes((long)valor, cultura),
            MetricaBanco.Comparaciones => valor.ToString("N1", cultura),
            _ => valor.ToString("N3", cultura)
        };

        public static string FormatoBytes(long bytes, IFormatProvider? cultura = null)
        {
            cultura ??= CultureInfo.CurrentCulture;
            if (bytes < 1024) return bytes.ToString("N0", cultura) + " B";
            if (bytes < 1024 * 1024) return (bytes / 1024.0).ToString("N1", cultura) + " KB";
            return (bytes / (1024.0 * 1024.0)).ToString("N1", cultura) + " MB";
        }

        /// <summary>Cuánto debería crecer una métrica al pasar de n1 a n2 según su complejidad (null si no se reconoce).</summary>
        public static double? FactorEsperado(string complejidad, int n1, int n2)
        {
            if (n1 <= 1 || n2 <= 1) return null;
            string c = complejidad.Replace(" ", "").ToLowerInvariant();
            if (c.StartsWith("o(n²)") || c.StartsWith("o(n^2)")) return Math.Pow((double)n2 / n1, 2);
            if (c.StartsWith("o(nlogn)")) return n2 * Math.Log(n2) / (n1 * Math.Log(n1));
            if (c.StartsWith("o(logn)")) return Math.Log(n2) / Math.Log(n1);
            if (c.StartsWith("o(1)")) return 1;
            if (c.StartsWith("o(n)")) return (double)n2 / n1;
            return null;
        }
    }
}
