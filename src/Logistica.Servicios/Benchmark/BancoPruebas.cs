using System;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Threading;
using Logistica.Algoritmos;
using Logistica.Dominio;
using Logistica.Estructuras;

namespace Logistica.Servicios
{
    /// <summary>Un renglón de resultados del banco de pruebas.</summary>
    public sealed class ResultadoMedicion
    {
        public string Prueba { get; init; } = "";        // "Ordenamiento" | "Búsqueda" | "Memoria" | "Estructuras"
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
        /// <summary>Bytes ocupados por la estructura (pruebas de memoria y de estructuras).</summary>
        public long Bytes { get; init; }
        /// <summary>Solo en ordenamientos: bytes de heap que el algoritmo reservó además del arreglo (memoria auxiliar medida).</summary>
        public long BytesAuxiliares { get; init; }
        /// <summary>Complejidad espacial teórica, como texto (O(1), O(log n), O(n)).</summary>
        public string EspacioTeorico { get; init; } = "";
        public bool Estable { get; init; }
    }

    /// <summary>Avance del banco de pruebas para la barra de progreso y el registro en pantalla.</summary>
    public sealed class ProgresoBanco
    {
        public double Porcentaje { get; init; }
        public string Mensaje { get; init; } = "";
        public int PasosHechos { get; init; }
        public int PasosTotales { get; init; }
        /// <summary>true mientras el paso en curso no puede medir su avance (por ejemplo, una Inserción de 100,000 datos).</summary>
        public bool Indeterminado { get; init; }
    }

    /// <summary>
    /// Banco de pruebas automatizado (Fase 6): genera 10,000 / 50,000 / 100,000 pedidos aleatorios y mide tiempos de reloj
    /// y de CPU, comparaciones, memoria auxiliar y memoria de las estructuras.
    /// </summary>
    /// <remarks>
    /// Los resultados se entregan <b>uno por uno</b> mediante <see cref="ResultadoListo"/> en cuanto se miden, de modo que
    /// la interfaz puede mostrar tablas y gráficas mientras el banco sigue corriendo. Cada prueba se puede ejecutar por
    /// separado y por tamaño, y se puede cancelar entre pasos. Los datos se generan en un <see cref="ArregloDinamico{T}"/>
    /// (memoria dinámica) y solo se copian a un arreglo de tamaño exacto para los algoritmos que lo necesitan.
    /// </remarks>
    public class BancoPruebas
    {
        public int[] Tamanos { get; set; } = (int[])ConfiguracionSistema.Actual.TamanosBenchmark.Clone();
        public int Repeticiones { get; set; } = ConfiguracionSistema.Actual.RepeticionesBenchmark;
        public bool IncluirInsercion { get; set; } = true;
        public int ConsultasPorPrueba { get; set; } = ConfiguracionSistema.Actual.ConsultasBusqueda;

        /// <summary>Mensajes de avance para mostrar en la interfaz o en consola.</summary>
        public event Action<string>? Progreso;

        /// <summary>Avance numérico (porcentaje y paso actual) para la barra de progreso.</summary>
        public event Action<ProgresoBanco>? Avance;

        /// <summary>Se dispara cada vez que termina una medición, antes de pasar a la siguiente.</summary>
        public event Action<ResultadoMedicion>? ResultadoListo;

        private int _pasosTotales;
        private int _pasosHechos;

        private static readonly AlgoritmoOrdenamiento[] Algoritmos =
            { AlgoritmoOrdenamiento.QuickSort, AlgoritmoOrdenamiento.MergeSort, AlgoritmoOrdenamiento.HeapSort, AlgoritmoOrdenamiento.Insercion };
        private static readonly CriterioOrden[] Criterios = { CriterioOrden.Peso, CriterioOrden.CodigoPostal, CriterioOrden.Urgencia };

        // ============================== PLAN Y AVANCE ==============================

        /// <summary>Cuántos pasos tendrá una corrida con las opciones actuales (sirve para el porcentaje).</summary>
        public int ContarPasos(bool ordenamientos, bool busquedas, bool estructuras)
        {
            int pasos = 0;
            foreach (int _ in Tamanos)
            {
                if (ordenamientos) pasos += 1 + MedicionesDeOrdenamiento();
                if (busquedas) pasos += 1 + 1 + 4;      // generar, construir índices, 4 métodos de búsqueda
                if (estructuras) pasos += 1 + 5;        // generar, 5 estructuras
            }
            return pasos;
        }

        private int MedicionesDeOrdenamiento() => Criterios.Length * 3 + (IncluirInsercion ? 1 : 0);

        /// <summary>Ejecuta las pruebas elegidas en orden, por tamaño, y devuelve todos los resultados.</summary>
        public ArregloDinamico<ResultadoMedicion> Ejecutar(bool ordenamientos, bool busquedas, bool estructuras,
                                                          int semilla = 0, CancellationToken cancelar = default)
        {
            if (semilla == 0) semilla = ConfiguracionSistema.Actual.SemillaDatos;
            var resultados = new ArregloDinamico<ResultadoMedicion>();
            _pasosTotales = ContarPasos(ordenamientos, busquedas, estructuras);
            _pasosHechos = 0;
            Calentar();

            foreach (int n in Tamanos)
            {
                if (ordenamientos) MedirOrdenamientos(n, semilla, resultados, cancelar);
                if (busquedas) MedirBusquedas(n, semilla, resultados, cancelar);
                if (estructuras) MedirEstructuras(n, semilla, resultados, cancelar);
            }
            Informar("Terminado.", indeterminado: false, completo: true);
            return resultados;
        }

        public ArregloDinamico<ResultadoMedicion> EjecutarOrdenamientos(int semilla = 0, CancellationToken cancelar = default) =>
            Ejecutar(true, false, false, semilla, cancelar);

        public ArregloDinamico<ResultadoMedicion> EjecutarBusquedas(int semilla = 0, CancellationToken cancelar = default) =>
            Ejecutar(false, true, false, semilla, cancelar);

        public ArregloDinamico<ResultadoMedicion> EjecutarEstructuras(int semilla = 0, CancellationToken cancelar = default) =>
            Ejecutar(false, false, true, semilla, cancelar);

        private void Paso(string mensaje, CancellationToken cancelar, bool indeterminado = false)
        {
            cancelar.ThrowIfCancellationRequested();
            Informar(mensaje, indeterminado, completo: false);
        }

        private void Informar(string mensaje, bool indeterminado, bool completo)
        {
            if (completo) _pasosHechos = _pasosTotales;
            Progreso?.Invoke(mensaje);
            Avance?.Invoke(new ProgresoBanco
            {
                Mensaje = mensaje,
                PasosHechos = _pasosHechos,
                PasosTotales = _pasosTotales,
                Porcentaje = _pasosTotales == 0 ? 100 : 100.0 * _pasosHechos / _pasosTotales,
                Indeterminado = indeterminado
            });
        }

        private void Terminado(ResultadoMedicion r, ArregloDinamico<ResultadoMedicion> acumulado)
        {
            acumulado.Agregar(r);
            _pasosHechos++;
            ResultadoListo?.Invoke(r);
        }

        // ============================== ORDENAMIENTO ==============================

        private void MedirOrdenamientos(int n, int semilla, ArregloDinamico<ResultadoMedicion> resultados, CancellationToken cancelar)
        {
            Paso($"Generando {n:N0} pedidos aleatorios…", cancelar, indeterminado: true);
            var original = GeneradorDatos.GenerarPedidosMasivosDinamico(n, semilla + n).ACopiaArreglo();
            _pasosHechos++;

            foreach (var criterio in Criterios)
            {
                var comparar = Comparador(criterio);
                foreach (var algoritmo in Algoritmos)
                {
                    if (algoritmo == AlgoritmoOrdenamiento.Insercion && (!IncluirInsercion || criterio != CriterioOrden.Peso))
                        continue; // el cuadrático solo se mide como referencia, por peso

                    bool lento = algoritmo == AlgoritmoOrdenamiento.Insercion && n >= UmbralInsercionLenta;
                    Paso($"n = {n:N0} · {algoritmo} por {criterio}…" + (lento ? " (O(n²): puede tardar varios segundos)" : ""), cancelar, lento);
                    Terminado(MedirOrdenamiento(original, algoritmo, criterio, comparar), resultados);
                }
            }
        }

        /// <summary>Desde este tamaño, la Inserción O(n²) tarda lo bastante como para avisar que la barra no avanza.</summary>
        private const int UmbralInsercionLenta = 50_000;

        private ResultadoMedicion MedirOrdenamiento(Pedido[] original, AlgoritmoOrdenamiento algoritmo, CriterioOrden criterio, Comparison<Pedido> comparar)
        {
            int n = original.Length;
            bool esCuadratico = algoritmo == AlgoritmoOrdenamiento.Insercion;
            int repeticiones = esCuadratico ? 1 : Repeticiones;
            var tiempos = new double[repeticiones];
            double cpuTotal = 0;
            long comparaciones = 0;
            long bytesAuxiliares = 0;

            for (int r = 0; r < repeticiones; r++)
            {
                var copia = Copiar(original);
                Comparison<Pedido> usado = comparar;
                long cuenta = 0;
                if (esCuadratico) usado = (a, b) => { cuenta++; return comparar(a, b); }; // una sola corrida: se cuenta en la misma

                PrepararMedicion();
                var cpuAntes = Process.GetCurrentProcess().TotalProcessorTime;
                long reservadoAntes = GC.GetAllocatedBytesForCurrentThread();
                var reloj = Stopwatch.StartNew();
                SelectorOrdenamiento.Ordenar(algoritmo, copia, usado);
                reloj.Stop();
                long reservado = GC.GetAllocatedBytesForCurrentThread() - reservadoAntes;
                cpuTotal += (Process.GetCurrentProcess().TotalProcessorTime - cpuAntes).TotalMilliseconds;
                tiempos[r] = reloj.Elapsed.TotalMilliseconds;
                bytesAuxiliares = Math.Max(bytesAuxiliares, reservado);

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
                Teorico = esCuadratico ? (double)n * n / 4 : n * Math.Log2(n),
                BytesAuxiliares = bytesAuxiliares,
                EspacioTeorico = SelectorOrdenamiento.EspacioTeorico(algoritmo),
                Estable = SelectorOrdenamiento.EsEstable(algoritmo)
            };
        }

        public static Comparison<Pedido> Comparador(CriterioOrden criterio) => criterio switch
        {
            CriterioOrden.Peso => (a, b) => a.Paquete.PesoKg.CompareTo(b.Paquete.PesoKg),
            CriterioOrden.CodigoPostal => (a, b) => string.CompareOrdinal(a.Paquete.CodigoPostalDestino, b.Paquete.CodigoPostalDestino),
            CriterioOrden.Urgencia => (a, b) => ((int)a.Servicio).CompareTo((int)b.Servicio), // solo 2 valores (muchas claves repetidas); sin boxing del enum
            _ => throw new ArgumentOutOfRangeException(nameof(criterio))
        };

        // ============================== BÚSQUEDA Y MEMORIA ==============================

        /// <summary>
        /// Compara la recuperación de pedidos por número de guía: secuencial O(n), binaria O(log n),
        /// ABB/AVL O(log n) y Tabla Hash O(1). Mide también el tiempo de construcción y la memoria de cada índice.
        /// </summary>
        private void MedirBusquedas(int n, int semilla, ArregloDinamico<ResultadoMedicion> resultados, CancellationToken cancelar)
        {
            Paso($"Búsquedas n = {n:N0}: generando pedidos…", cancelar, indeterminado: true);
            var pedidos = GeneradorDatos.GenerarPedidosMasivosDinamico(n, semilla + n).ACopiaArreglo();
            _pasosHechos++;

            Paso($"Búsquedas n = {n:N0}: construyendo índices (hash, ABB, arreglo ordenado)…", cancelar, indeterminado: true);
            long antes = MemoriaActual();
            var reloj = Stopwatch.StartNew();
            var hash = new TablaHash<string, Pedido>(new FuncionHashFnv1a());
            foreach (var p in pedidos) hash.Insertar(p.Id, p);
            double msHash = reloj.Elapsed.TotalMilliseconds;
            long bytesHash = MemoriaActual() - antes;

            antes = MemoriaActual();
            reloj.Restart();
            var arbol = new ArbolBinarioBusqueda<string, Pedido>(StringComparer.Ordinal);
            foreach (var p in pedidos) arbol.Insertar(p.Id, p);
            double msArbol = reloj.Elapsed.TotalMilliseconds;
            long bytesArbol = MemoriaActual() - antes;

            antes = MemoriaActual();
            reloj.Restart();
            var ordenado = Copiar(pedidos);
            Ordenamientos.QuickSort(ordenado, (a, b) => string.CompareOrdinal(a.Id, b.Id));
            double msArreglo = reloj.Elapsed.TotalMilliseconds;
            long bytesArreglo = MemoriaActual() - antes;
            _pasosHechos++;

            Terminado(new ResultadoMedicion { Prueba = "Memoria", Algoritmo = "Tabla Hash", Criterio = "construcción", N = n, TiempoMs = msHash, Bytes = bytesHash, Complejidad = "O(n + m)", EspacioTeorico = "O(n + m)" }, resultados);
            Terminado(new ResultadoMedicion { Prueba = "Memoria", Algoritmo = "ABB (AVL)", Criterio = "construcción", N = n, TiempoMs = msArbol, Bytes = bytesArbol, Complejidad = "O(n)", EspacioTeorico = "O(n)" }, resultados);
            Terminado(new ResultadoMedicion { Prueba = "Memoria", Algoritmo = "Arreglo ordenado", Criterio = "construcción", N = n, TiempoMs = msArreglo, Bytes = bytesArreglo, Complejidad = "O(n)", EspacioTeorico = "O(n)" }, resultados);
            _pasosHechos -= 3; // las tres filas de memoria comparten el paso de construcción

            // Consultas: guías existentes elegidas al azar (las mismas para los cuatro métodos)
            var rnd = new Random(semilla);
            var consultas = new string[ConsultasPorPrueba];
            for (int i = 0; i < consultas.Length; i++) consultas[i] = pedidos[rnd.Next(n)].Id;

            Paso($"Búsquedas n = {n:N0}: secuencial…", cancelar);
            Terminado(MedirBusqueda("Secuencial", "O(n)", n, n / 2.0, consultas, guia => Busquedas.Secuencial(pedidos, p => p.Id == guia) + 1), resultados);

            Paso($"Búsquedas n = {n:N0}: binaria…", cancelar);
            Terminado(MedirBusqueda("Binaria", "O(log n)", n, Math.Log2(n), consultas, guia =>
            {
                int cuenta = 0;
                Busquedas.Binaria(ordenado, guia, (p, g) => { cuenta++; return string.CompareOrdinal(p.Id, g); });
                return cuenta;
            }), resultados);

            Paso($"Búsquedas n = {n:N0}: ABB (AVL)…", cancelar);
            var camino = new ArregloDinamico<string>(32);
            Terminado(MedirBusqueda("ABB (AVL)", "O(log n)", n, Math.Log2(n), consultas, guia =>
            {
                camino.Limpiar();
                arbol.BuscarConTraza(guia, out _, camino);
                return camino.Cantidad;
            }), resultados);

            Paso($"Búsquedas n = {n:N0}: Tabla Hash…", cancelar);
            Terminado(MedirBusqueda("Tabla Hash", "O(1)", n, 1 + hash.FactorCarga / 2, consultas, guia =>
            {
                hash.BuscarConTraza(guia, out _, out _, out int comparaciones);
                return comparaciones;
            }), resultados);

            GC.KeepAlive(hash);
            GC.KeepAlive(arbol);
            GC.KeepAlive(ordenado);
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

        // ============================== ESTRUCTURAS (MEMORIA DINÁMICA) ==============================

        /// <summary>
        /// Inserta n pedidos en cada estructura y compara tiempo y memoria: un arreglo estático de tamaño exacto, el arreglo dinámico
        /// (crece por duplicación y desperdicia hasta la mitad de su capacidad), la lista enlazada (un nodo por elemento), el ABB y la Tabla Hash.
        /// </summary>
        private void MedirEstructuras(int n, int semilla, ArregloDinamico<ResultadoMedicion> resultados, CancellationToken cancelar)
        {
            Paso($"Estructuras n = {n:N0}: generando pedidos…", cancelar, indeterminado: true);
            var pedidos = GeneradorDatos.GenerarPedidosMasivosDinamico(n, semilla + n).ACopiaArreglo();
            _pasosHechos++;

            Paso($"Estructuras n = {n:N0}: arreglo estático…", cancelar);
            Terminado(MedirConstruccion("Arreglo estático", "O(n)", n, () =>
            {
                var a = new Pedido[n];
                for (int i = 0; i < n; i++) a[i] = pedidos[i];
                return a;
            }), resultados);

            Paso($"Estructuras n = {n:N0}: arreglo dinámico…", cancelar);
            Terminado(MedirConstruccion("Arreglo dinámico", "O(n) amortizado", n, () =>
            {
                var a = new ArregloDinamico<Pedido>();            // empieza chico y se duplica
                foreach (var p in pedidos) a.Agregar(p);
                return a;
            }), resultados);

            Paso($"Estructuras n = {n:N0}: lista enlazada…", cancelar);
            Terminado(MedirConstruccion("Lista enlazada", "O(n)", n, () =>
            {
                var l = new ListaEnlazada<Pedido>();
                foreach (var p in pedidos) l.AgregarAlFinal(p);
                return l;
            }), resultados);

            Paso($"Estructuras n = {n:N0}: ABB (AVL)…", cancelar);
            Terminado(MedirConstruccion("ABB (AVL)", "O(n log n)", n, () =>
            {
                var t = new ArbolBinarioBusqueda<string, Pedido>(StringComparer.Ordinal);
                foreach (var p in pedidos) t.Insertar(p.Id, p);
                return t;
            }), resultados);

            Paso($"Estructuras n = {n:N0}: Tabla Hash…", cancelar);
            Terminado(MedirConstruccion("Tabla Hash", "O(n) promedio", n, () =>
            {
                var h = new TablaHash<string, Pedido>(new FuncionHashFnv1a());
                foreach (var p in pedidos) h.Insertar(p.Id, p);
                return h;
            }), resultados);
            GC.KeepAlive(pedidos);
        }

        private ResultadoMedicion MedirConstruccion(string estructura, string complejidad, int n, Func<object> construir)
        {
            GC.KeepAlive(construir());      // corrida de calentamiento: el JIT no debe caer dentro del tiempo medido
            PrepararMedicion();
            long antes = GC.GetTotalMemory(forceFullCollection: true);
            long reservadoAntes = GC.GetAllocatedBytesForCurrentThread();
            var reloj = Stopwatch.StartNew();
            object estructuraConstruida = construir();
            reloj.Stop();
            long reservado = GC.GetAllocatedBytesForCurrentThread() - reservadoAntes;
            long retenido = GC.GetTotalMemory(forceFullCollection: true) - antes;
            GC.KeepAlive(estructuraConstruida);

            return new ResultadoMedicion
            {
                Prueba = "Estructuras",
                Algoritmo = estructura,
                Criterio = "n inserciones",
                N = n,
                TiempoMs = reloj.Elapsed.TotalMilliseconds,
                Bytes = Math.Max(retenido, 0),
                BytesAuxiliares = reservado,            // todo lo que se reservó durante la construcción (incluye copias al crecer)
                Complejidad = complejidad,
                EspacioTeorico = "O(n)"
            };
        }

        // ============================== UTILIDADES ==============================

        /// <summary>Exporta los resultados a CSV (separado por comas, punto decimal) para graficarlos.</summary>
        public static string ACsv(ArregloDinamico<ResultadoMedicion> resultados)
        {
            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder("Prueba,Algoritmo,Criterio,N,TiempoMs,CpuMs,Comparaciones,Teorico,Complejidad,EspacioTeorico,Bytes,BytesAuxiliares,Estable\n");
            foreach (var r in resultados)
                sb.Append(r.Prueba).Append(',').Append(r.Algoritmo.Replace(',', ';')).Append(',').Append(r.Criterio.Replace(',', ';')).Append(',')
                  .Append(r.N.ToString(inv)).Append(',').Append(r.TiempoMs.ToString("0.####", inv)).Append(',')
                  .Append(r.CpuMs.ToString("0.####", inv)).Append(',').Append(r.Comparaciones.ToString("0.##", inv)).Append(',')
                  .Append(r.Teorico.ToString("0.##", inv)).Append(',').Append(r.Complejidad).Append(',').Append(r.EspacioTeorico).Append(',')
                  .Append(r.Bytes.ToString(inv)).Append(',').Append(r.BytesAuxiliares.ToString(inv)).Append(',')
                  .Append(r.Estable ? "si" : "no").Append('\n');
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

        /// <summary>Tamaño de la muestra con la que se calienta el JIT antes de medir.</summary>
        private const int TamanoCalentamiento = 2_000;

        /// <summary>Ejecuta cada algoritmo una vez con pocos datos para que el compilador JIT no contamine la primera medición.</summary>
        private static void Calentar()
        {
            var datos = GeneradorDatos.GenerarPedidosMasivos(TamanoCalentamiento, 1);
            foreach (var a in Algoritmos)
                foreach (var c in Criterios)
                    SelectorOrdenamiento.Ordenar(a, Copiar(datos), Comparador(c));

            var hash = new TablaHash<string, Pedido>(new FuncionHashFnv1a());
            var arbol = new ArbolBinarioBusqueda<string, Pedido>(StringComparer.Ordinal);
            foreach (var p in datos) { hash.Insertar(p.Id, p); arbol.Insertar(p.Id, p); }
            GC.KeepAlive(hash);
            GC.KeepAlive(arbol);
        }
    }
}
