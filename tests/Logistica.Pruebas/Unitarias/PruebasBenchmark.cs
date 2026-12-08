using Logistica.Algoritmos;
using Logistica.Dominio;
using Logistica.Estructuras;
using Logistica.Servicios;

namespace Logistica.Pruebas.Unitarias
{
    /// <summary>Banco de pruebas incremental (CP95–CP102): progreso, resultados en vivo, cancelación, memoria y tablas. Usa muestras pequeñas.</summary>
    [TestClass]
    public class PruebasBenchmark
    {
        private static BancoPruebas BancoChico(params int[] tamanos) =>
            new BancoPruebas { Tamanos = tamanos, Repeticiones = 2, ConsultasPorPrueba = 100, IncluirInsercion = true };

        [TestMethod]
        public void CP95_Banco_EntregaCadaResultadoEnVivoYElProgresoLlegaAl100()
        {
            var banco = BancoChico(600, 1200);
            var vivos = new List<ResultadoMedicion>();
            var avances = new List<ProgresoBanco>();
            banco.ResultadoListo += vivos.Add;
            banco.Avance += avances.Add;
            int pasosEsperados = banco.ContarPasos(true, true, true);
            var resultados = banco.Ejecutar(true, true, true);

            Assert.AreEqual(resultados.Cantidad, vivos.Count, "cada medición se entregó al terminar, no al final");
            Assert.AreEqual(100.0, avances[avances.Count - 1].Porcentaje, 1e-9);
            Assert.AreEqual(pasosEsperados, avances[avances.Count - 1].PasosTotales);
            for (int i = 1; i < avances.Count; i++)
                Assert.IsTrue(avances[i].Porcentaje >= avances[i - 1].Porcentaje, "la barra nunca retrocede");
            Assert.IsTrue(avances.Exists(a => a.Porcentaje > 0 && a.Porcentaje < 100), "hubo avances intermedios para pintar la barra");
            // por tamaño: 10 de ordenamiento + 3 de memoria + 4 de búsqueda + 5 de estructuras = 22
            Assert.AreEqual(2 * 22, resultados.Cantidad);
        }

        [TestMethod]
        public void CP96_Banco_PuedeCancelarseYConservaLoMedido()
        {
            var banco = BancoChico(600, 1200);
            using var cts = new CancellationTokenSource();
            int listos = 0;
            banco.ResultadoListo += _ => { if (++listos == 3) cts.Cancel(); };
            Assert.ThrowsException<OperationCanceledException>(() => banco.Ejecutar(true, true, true, cancelar: cts.Token));
            Assert.IsTrue(listos >= 3 && listos < 44, $"se midieron {listos} antes de cancelar: lo ya entregado se conserva en pantalla");
        }

        [TestMethod]
        public void CP97_Banco_SePuedeCorrerCadaPruebaPorSeparado()
        {
            var banco = BancoChico(500);
            var soloOrden = banco.EjecutarOrdenamientos();
            foreach (var r in soloOrden) Assert.AreEqual("Ordenamiento", r.Prueba);
            Assert.AreEqual(10, soloOrden.Cantidad, "3 algoritmos × 3 criterios + Inserción por peso");
            var soloBusqueda = banco.EjecutarBusquedas();
            foreach (var r in soloBusqueda) Assert.IsTrue(r.Prueba == "Búsqueda" || r.Prueba == "Memoria");
            Assert.AreEqual(7, soloBusqueda.Cantidad);
            banco.IncluirInsercion = false;
            Assert.AreEqual(9, banco.EjecutarOrdenamientos().Cantidad, "sin Inserción");
            Assert.AreEqual(0, new BancoPruebas { Tamanos = new[] { 100 } }.ContarPasos(false, false, false));
        }

        [TestMethod]
        public void CP98_Banco_MideLaMemoriaAuxiliarDeCadaOrdenamiento()
        {
            var banco = BancoChico(20_000);
            banco.IncluirInsercion = false;
            var r = banco.EjecutarOrdenamientos();
            ResultadoMedicion Buscar(string alg) { foreach (var x in r) if (x.Algoritmo == alg && x.Criterio == "Peso") return x; throw new Exception(alg); }
            var merge = Buscar("MergeSort"); var quick = Buscar("QuickSort"); var heap = Buscar("HeapSort");
            Assert.IsTrue(merge.BytesAuxiliares >= 20_000 * 8, $"MergeSort reserva un arreglo auxiliar de n referencias: {merge.BytesAuxiliares} B");
            Assert.IsTrue(quick.BytesAuxiliares < 4096, $"QuickSort ordena en sitio: {quick.BytesAuxiliares} B");
            Assert.IsTrue(heap.BytesAuxiliares < 4096, $"HeapSort ordena en sitio: {heap.BytesAuxiliares} B");
            Assert.AreEqual("O(n)", merge.EspacioTeorico); Assert.AreEqual("O(log n)", quick.EspacioTeorico); Assert.AreEqual("O(1)", heap.EspacioTeorico);
            Assert.IsTrue(merge.Estable && !quick.Estable && !heap.Estable);
        }

        [TestMethod]
        public void CP99_Banco_EstructurasDinamicasContraEstaticas()
        {
            var r = BancoChico(5_000).EjecutarEstructuras();
            Assert.AreEqual(5, r.Cantidad);
            long Bytes(string nombre) { foreach (var x in r) if (x.Algoritmo == nombre) return x.Bytes; throw new Exception(nombre); }
            Assert.IsTrue(Bytes("Lista enlazada") > Bytes("Arreglo estático"), "cada nodo de la lista paga su propio encabezado");
            Assert.IsTrue(Bytes("Arreglo dinámico") >= Bytes("Arreglo estático"), "la capacidad sobrante cuesta memoria");
            Assert.IsTrue(Bytes("Tabla Hash") > Bytes("Arreglo estático"));
            foreach (var x in r) Assert.IsTrue(x.TiempoMs >= 0 && x.N == 5_000);
        }

        [TestMethod]
        public void CP100_Resumen_TablasComparativasYCrecimientoEsperado()
        {
            var banco = BancoChico(2_000, 8_000);
            var r = banco.Ejecutar(true, true, true);
            var tamanos = ResumenBanco.TamanosPresentes(r);
            Assert.AreEqual(2, tamanos.Cantidad); Assert.AreEqual(2_000, tamanos[0]); Assert.AreEqual(8_000, tamanos[1]);

            var tiempos = ResumenBanco.Comparativa(r, "Ordenamiento", MetricaBanco.TiempoMs, "Peso", System.Globalization.CultureInfo.InvariantCulture);
            Assert.AreEqual(4, tiempos.Filas.Cantidad, "QuickSort, MergeSort, HeapSort e Inserción");
            Assert.AreEqual(6, tiempos.Columnas.Length, "Algoritmo, dos tamaños, Crecimiento, Esperado y Complejidad");
            Assert.AreEqual("n = 2,000", tiempos.Columnas[1]);
            foreach (var fila in tiempos.Filas) Assert.AreEqual(tiempos.Columnas.Length, fila.Length);

            var memoria = ResumenBanco.Comparativa(r, "Ordenamiento", MetricaBanco.BytesAuxiliares, "Peso", System.Globalization.CultureInfo.InvariantCulture);
            Assert.AreEqual(4, memoria.Columnas.Length, "las métricas de memoria no llevan columnas de crecimiento");

            var tve = ResumenBanco.TiempoVsEspacio(r, System.Globalization.CultureInfo.InvariantCulture);
            Assert.AreEqual(4, tve.Filas.Cantidad);
            foreach (var fila in tve.Filas)
                if (fila[0] == "MergeSort") Assert.IsTrue(fila[5].Contains("memoria") || fila[5] == "Equilibrado", fila[5]);
            Assert.IsTrue(ResumenBanco.Ganadores(r, System.Globalization.CultureInfo.InvariantCulture).Filas.Cantidad >= 6);

            Assert.AreEqual(1.0, ResumenBanco.FactorEsperado("O(1)", 1000, 4000)!.Value, 1e-9);
            Assert.AreEqual(4.0, ResumenBanco.FactorEsperado("O(n)", 1000, 4000)!.Value, 1e-9);
            Assert.AreEqual(16.0, ResumenBanco.FactorEsperado("O(n²)", 1000, 4000)!.Value, 1e-9);
            Assert.AreEqual(4.0 * Math.Log(4000) / Math.Log(1000), ResumenBanco.FactorEsperado("O(n log n)", 1000, 4000)!.Value, 1e-9);
            Assert.IsNull(ResumenBanco.FactorEsperado("O(2^n)", 1000, 4000));
            Assert.IsNull(ResumenBanco.FactorEsperado("O(n)", 1, 4000));
        }

        [TestMethod]
        public void CP101_Resumen_ConResultadosVaciosNoFalla()
        {
            var vacio = new ArregloDinamico<ResultadoMedicion>();
            Assert.AreEqual(0, ResumenBanco.TamanosPresentes(vacio).Cantidad);
            Assert.AreEqual(0, ResumenBanco.Comparativa(vacio, "Ordenamiento", MetricaBanco.TiempoMs).Filas.Cantidad);
            Assert.AreEqual(0, ResumenBanco.TiempoVsEspacio(vacio).Filas.Cantidad);
            Assert.AreEqual(0, ResumenBanco.Ganadores(vacio).Filas.Cantidad);
            Assert.AreEqual("512 B", ResumenBanco.FormatoBytes(512, System.Globalization.CultureInfo.InvariantCulture));
            Assert.AreEqual("1.5 KB", ResumenBanco.FormatoBytes(1536, System.Globalization.CultureInfo.InvariantCulture));
            Assert.AreEqual("2.0 MB", ResumenBanco.FormatoBytes(2 * 1024 * 1024, System.Globalization.CultureInfo.InvariantCulture));
        }

        [TestMethod]
        public void CP102_Csv_IncluyeColumnasNuevasYUnRenglonPorMedicion()
        {
            var r = BancoChico(500).EjecutarOrdenamientos();
            var lineas = BancoPruebas.ACsv(r).TrimEnd('\n').Split('\n');
            Assert.AreEqual(r.Cantidad + 1, lineas.Length);
            Assert.IsTrue(lineas[0].Contains("BytesAuxiliares") && lineas[0].Contains("EspacioTeorico") && lineas[0].Contains("Estable"));
            Assert.AreEqual(lineas[0].Split(',').Length, lineas[1].Split(',').Length, "mismo número de columnas en cada renglón");
        }

        [TestMethod]
        public void CP103_Generador_MasivoDinamicoEsReproducibleYValido()
        {
            ConfiguracionSistema.RestablecerValoresPorOmision();
            var a = GeneradorDatos.GenerarPedidosMasivosDinamico(300, 5);
            var b = GeneradorDatos.GenerarPedidosMasivos(300, 5);
            Assert.AreEqual(300, a.Cantidad); Assert.AreEqual(300, b.Length);
            for (int i = 0; i < 300; i++) { Assert.AreEqual(a[i].Id, b[i].Id); Assert.AreEqual(a[i].Paquete.PesoKg, b[i].Paquete.PesoKg, 1e-12); }
            bool ambos = false, volOExcede = false;
            foreach (var p in b) { if (p.Paquete.OrigenId == "ALM-01") ambos = true; if (p.Paquete.VolumenCm3 > ConfiguracionSistema.Actual.VolumenMaximoPaqueteCm3) volOExcede = true; }
            Assert.IsTrue(ambos); Assert.IsFalse(volOExcede);
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => GeneradorDatos.GenerarPedidosMasivosDinamico(-1, 1));
            Assert.AreEqual(0, GeneradorDatos.GenerarPedidosMasivosDinamico(0, 1).Cantidad);
        }
    }
}
