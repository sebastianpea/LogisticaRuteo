using System;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using Logistica.Algoritmos;
using Logistica.Dominio;
using Logistica.Estructuras;

namespace Logistica.Servicios
{
    /// <summary>Un renglón de resultados del banco de pruebas.</summary>
    public sealed class ResultadoMedicion
    {
        public string Prueba { get; init; } = "";        // "Ordenamiento" | "Búsqueda" | "Memoria"
        public string Algoritmo { get; init; } = "";
        public string Criterio { get; init; } = "";
        public int N { get; init; }
        /// <summary>Tiempo de reloj (mediana de las repeticiones), en milisegundos.</summary>
        public double TiempoMs { get; init; }
        /// <summary>Tiempo de CPU del proceso consumido durante la medición, en milisegundos.</summary>
        public double CpuMs { get; init; }
        /// <summary>Comparaciones contadas (en búsquedas: promedio por consulta).</summary>
        public double Comparaciones { get; init; }
        public string Complejidad { get; init; } = "";
        /// <summary>Valor teórico de comparaciones para el mismo n (n·log2 n, n²/4, log2 n, n/2 o 1).</summary>
        public double Teorico { get; init; }
        /// <summary>Solo en pruebas de memoria: bytes ocupados por la estructura.</summary>
        public long Bytes { get; init; }
    }

    /// <summary>
    /// Banco de pruebas automatizado (Fase 6): genera 10,000 / 50,000 / 100,000 pedidos aleatorios
    /// y mide tiempos de reloj y de CPU, comparaciones y memoria.
    /// </summary>
    public class BancoPruebas
    {
        public int[] Tamanos { get; set; } = { 10_000, 50_000, 100_000 };
        public int Repeticiones { get; set; } = 5;
        public bool IncluirInsercion { get; set; } = true;
        public int ConsultasPorPrueba { get; set; } = 2_000;

        /// <summary>Mensajes de avance para mostrar en la interfaz o en consola.</summary>
        public event Action<string>? Progreso;

        // ============================== ORDENAMIENTO ==============================

        public ArregloDinamico<ResultadoMedicion> EjecutarOrdenamientos(int semilla = 2026)
        {
            var resultados = new ArregloDinamico<ResultadoMedicion>();
            Calentar();

            foreach (int n in Tamanos)
            {
                Progreso?.Invoke($"Generando {n:N0} pedidos aleatorios…");
                var original = GeneradorDatos.GenerarPedidosMasivos(n, semilla + n);

                foreach (CriterioOrden criterio in new[] { CriterioOrden.Peso, CriterioOrden.CodigoPostal, CriterioOrden.Urgencia })
                {
                    var comparar = Comparador(criterio);
                    foreach (AlgoritmoOrdenamiento algoritmo in new[] { AlgoritmoOrdenamiento.QuickSort, AlgoritmoOrdenamiento.MergeSort, AlgoritmoOrdenamiento.HeapSort, AlgoritmoOrdenamiento.Insercion })
                    {
                        if (algoritmo == AlgoritmoOrdenamiento.Insercion && (!IncluirInsercion || criterio != CriterioOrden.Peso))
                            continue; // el cuadrático solo se mide como referencia, por peso

                        Progreso?.Invoke($"n = {n:N0} · {algoritmo} por {criterio}…");
                        resultados.Agregar(MedirOrdenamiento(original, algoritmo, criterio, comparar));
                    }
                }
            }
            return resultados;
        }

        private ResultadoMedicion MedirOrdenamiento(Pedido[] original, AlgoritmoOrdenamiento algoritmo, CriterioOrden criterio, Comparison<Pedido> comparar)
        {
            int n = original.Length;
            bool esCuadratico = algoritmo == AlgoritmoOrdenamiento.Insercion;
            int repeticiones = esCuadratico ? 1 : Repeticiones;
            var tiempos = new double[repeticiones];
            double cpuTotal = 0;
            long comparaciones = 0;

            for (int r = 0; r < repeticiones; r++)
            {
                var copia = Copiar(original);
                Comparison<Pedido> usado = comparar;
                long cuenta = 0;
                if (esCuadratico) usado = (a, b) => { cuenta++; return comparar(a, b); }; // una sola corrida: se cuenta en la misma

                PrepararMedicion();
                var cpuAntes = Process.GetCurrentProcess().TotalProcessorTime;
                var reloj = Stopwatch.StartNew();
                SelectorOrdenamiento.Ordenar(algoritmo, copia, usado);
                reloj.Stop();
                cpuTotal += (Process.GetCurrentProcess().TotalProcessorTime - cpuAntes).TotalMilliseconds;
                tiempos[r] = reloj.Elapsed.TotalMilliseconds;

                if (!Ordenamientos.EstaOrdenado(copia, comparar))
                    throw new InvalidOperationException($"{algoritmo} no ordenó correctamente.");
                if (esCuadratico) comparaciones = cuenta;
            }

            if (!esCuadratico) // corrida aparte para contar comparaciones sin afectar el tiempo
            {
                var copia = Copiar(original);
                long cuenta = 0;
                SelectorOrdenamiento.Ordenar(algoritmo, copia, (a, b) => { cuenta++; return comparar(a, b); });
                comparaciones = cuenta;
            }

            return new ResultadoMedicion
            {
                Prueba = "Ordenamiento",
                Algoritmo = algoritmo.ToString(),
                Criterio = criterio.ToString(),
                N = n,
                TiempoMs = Mediana(tiempos),
                CpuMs = cpuTotal / repeticiones,
                Comparaciones = comparaciones,
                Complejidad = SelectorOrdenamiento.ComplejidadTeorica(algoritmo),
                Teorico = esCuadratico ? (double)n * n / 4 : n * Math.Log2(n)
            };
        }

        public static Comparison<Pedido> Comparador(CriterioOrden criterio) => criterio switch
        {
            CriterioOrden.Peso => (a, b) => a.Paquete.PesoKg.CompareTo(b.Paquete.PesoKg),
            CriterioOrden.CodigoPostal => (a, b) => string.CompareOrdinal(a.Paquete.CodigoPostalDestino, b.Paquete.CodigoPostalDestino),
            CriterioOrden.Urgencia => (a, b) => a.Servicio.CompareTo(b.Servicio), // solo 2 valores: muchas claves repetidas
            _ => throw new ArgumentOutOfRangeException(nameof(criterio))
        };

        // ============================== BÚSQUEDA ==============================

        /// <summary>
        /// Compara la recuperación de pedidos por número de guía: secuencial O(n), binaria O(log n),
        /// ABB/AVL O(log n) y Tabla Hash O(1). Mide también la memoria de cada índice.
        /// </summary>
        public ArregloDinamico<ResultadoMedicion> EjecutarBusquedas(int semilla = 2026)
        {
            var resultados = new ArregloDinamico<ResultadoMedicion>();
            foreach (int n in Tamanos)
            {
                Progreso?.Invoke($"Búsquedas con n = {n:N0}…");
                var pedidos = GeneradorDatos.GenerarPedidosMasivos(n, semilla + n);

                long antes = MemoriaActual();
                var hash = new TablaHash<string, Pedido>(new FuncionHashFnv1a());
                foreach (var p in pedidos) hash.Insertar(p.Id, p);
                long bytesHash = MemoriaActual() - antes;

                antes = MemoriaActual();
                var arbol = new ArbolBinarioBusqueda<string, Pedido>(StringComparer.Ordinal);
                foreach (var p in pedidos) arbol.Insertar(p.Id, p);
                long bytesArbol = MemoriaActual() - antes;

                antes = MemoriaActual();
                var ordenado = Copiar(pedidos);
                Ordenamientos.QuickSort(ordenado, (a, b) => string.CompareOrdinal(a.Id, b.Id));
                long bytesArreglo = MemoriaActual() - antes;

                // Consultas: guías existentes elegidas al azar (las mismas para los cuatro métodos)
                var rnd = new Random(semilla);
                var consultas = new string[ConsultasPorPrueba];
                for (int i = 0; i < consultas.Length; i++) consultas[i] = pedidos[rnd.Next(n)].Id;

                resultados.Agregar(MedirBusqueda("Secuencial", "O(n)", n, n / 2.0, consultas, guia =>
                {
                    int i = Busquedas.Secuencial(pedidos, p => p.Id == guia);
                    return i + 1;
                }));
                resultados.Agregar(MedirBusqueda("Binaria", "O(log n)", n, Math.Log2(n), consultas, guia =>
                {
                    int cuenta = 0;
                    Busquedas.Binaria(ordenado, guia, (p, g) => { cuenta++; return string.CompareOrdinal(p.Id, g); });
                    return cuenta;
                }));
                var camino = new ArregloDinamico<string>(32);
                resultados.Agregar(MedirBusqueda("ABB (AVL)", "O(log n)", n, Math.Log2(n), consultas, guia =>
                {
                    camino.Limpiar();
                    arbol.BuscarConTraza(guia, out _, camino);
                    return camino.Cantidad;
                }));
                resultados.Agregar(MedirBusqueda("Tabla Hash", "O(1)", n, 1 + hash.FactorCarga / 2, consultas, guia =>
                {
                    hash.BuscarConTraza(guia, out _, out _, out int comparaciones);
                    return comparaciones;
                }));

                resultados.Agregar(new ResultadoMedicion { Prueba = "Memoria", Algoritmo = "Tabla Hash", N = n, Bytes = bytesHash, Complejidad = "O(n + m)" });
                resultados.Agregar(new ResultadoMedicion { Prueba = "Memoria", Algoritmo = "ABB (AVL)", N = n, Bytes = bytesArbol, Complejidad = "O(n)" });
                resultados.Agregar(new ResultadoMedicion { Prueba = "Memoria", Algoritmo = "Arreglo ordenado", N = n, Bytes = bytesArreglo, Complejidad = "O(n)" });
                GC.KeepAlive(hash);
                GC.KeepAlive(arbol);
                GC.KeepAlive(ordenado);
            }
            return resultados;
        }

        /// <param name="buscar">Hace una búsqueda y devuelve cuántas comparaciones necesitó.</param>
        private ResultadoMedicion MedirBusqueda(string metodo, string complejidad, int n, double teorico,
                                                string[] consultas, Func<string, int> buscar)
        {
            // Pasada sin medir para contar comparaciones y calentar el JIT
            long totalComparaciones = 0;
            foreach (var g in consultas) totalComparaciones += buscar(g);

            var tiempos = new double[Repeticiones];
            double cpu = 0;
            for (int r = 0; r < Repeticiones; r++)
            {
                PrepararMedicion();
                var cpuAntes = Process.GetCurrentProcess().TotalProcessorTime;
                var reloj = Stopwatch.StartNew();
                foreach (var g in consultas) buscar(g);
                reloj.Stop();
                cpu += (Process.GetCurrentProcess().TotalProcessorTime - cpuAntes).TotalMilliseconds;
                tiempos[r] = reloj.Elapsed.TotalMilliseconds;
            }

            return new ResultadoMedicion
            {
                Prueba = "Búsqueda",
                Algoritmo = metodo,
                Criterio = $"{consultas.Length} consultas",
                N = n,
                TiempoMs = Mediana(tiempos),
                CpuMs = cpu / Repeticiones,
                Comparaciones = (double)totalComparaciones / consultas.Length,
                Complejidad = complejidad,
                Teorico = teorico
            };
        }

        // ============================== UTILIDADES ==============================

        /// <summary>Exporta los resultados a CSV (separado por comas, punto decimal) para graficarlos.</summary>
        public static string ACsv(ArregloDinamico<ResultadoMedicion> resultados)
        {
            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder("Prueba,Algoritmo,Criterio,N,TiempoMs,CpuMs,Comparaciones,Teorico,Complejidad,Bytes\n");
            foreach (var r in resultados)
                sb.Append(r.Prueba).Append(',').Append(r.Algoritmo).Append(',').Append(r.Criterio).Append(',')
                  .Append(r.N.ToString(inv)).Append(',').Append(r.TiempoMs.ToString("0.####", inv)).Append(',')
                  .Append(r.CpuMs.ToString("0.####", inv)).Append(',').Append(r.Comparaciones.ToString("0.##", inv)).Append(',')
                  .Append(r.Teorico.ToString("0.##", inv)).Append(',').Append(r.Complejidad).Append(',')
                  .Append(r.Bytes.ToString(inv)).Append('\n');
            return sb.ToString();
        }

        private static Pedido[] Copiar(Pedido[] origen)
        {
            var copia = new Pedido[origen.Length];
            for (int i = 0; i < origen.Length; i++) copia[i] = origen[i];
            return copia;
        }

        private static double Mediana(double[] valores)
        {
            var copia = (double[])valores.Clone();
            Ordenamientos.Insercion(copia, (a, b) => a.CompareTo(b));
            int m = copia.Length / 2;
            return copia.Length % 2 == 1 ? copia[m] : (copia[m - 1] + copia[m]) / 2;
        }

        /// <summary>Recolecta basura antes de medir para que una pausa del GC no caiga dentro de la medición.</summary>
        private static void PrepararMedicion()
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }

        private static long MemoriaActual()
        {
            PrepararMedicion();
            return GC.GetTotalMemory(forceFullCollection: true);
        }

        /// <summary>Ejecuta cada algoritmo una vez con pocos datos para que el compilador JIT no contamine la primera medición.</summary>
        private static void Calentar()
        {
            var datos = GeneradorDatos.GenerarPedidosMasivos(2_000, 1);
            foreach (AlgoritmoOrdenamiento a in new[] { AlgoritmoOrdenamiento.QuickSort, AlgoritmoOrdenamiento.MergeSort, AlgoritmoOrdenamiento.HeapSort, AlgoritmoOrdenamiento.Insercion })
                foreach (CriterioOrden c in new[] { CriterioOrden.Peso, CriterioOrden.CodigoPostal, CriterioOrden.Urgencia })
                    SelectorOrdenamiento.Ordenar(a, Copiar(datos), Comparador(c));
        }
    }
}
