using Logistica.Algoritmos;
using Logistica.Estructuras;

namespace Logistica.Pruebas.Unitarias
{
    /// <summary>Pruebas de Dijkstra, reconstrucción de ruta, ordenamientos y búsquedas (CP-32 a CP-43).</summary>
    [TestClass]
    public class PruebasAlgoritmos
    {
        /// <summary>
        /// Grafo de ejemplo (dirigido) con caminos mínimos conocidos:
        /// s→t 10, s→y 5, t→x 1, t→y 2, y→t 3, y→x 9, y→z 2, x→z 4, z→x 6, z→s 7.
        /// Distancias mínimas desde s: s=0, t=8, x=9, y=5, z=7.
        /// </summary>
        private static GrafoPonderado<string> GrafoClasico()
        {
            var g = new GrafoPonderado<string>(esDirigido: true);
            foreach (var v in new[] { "s", "t", "x", "y", "z" }) g.AgregarVertice(v, v);
            g.AgregarArista("s", "t", 10); g.AgregarArista("s", "y", 5);
            g.AgregarArista("t", "x", 1); g.AgregarArista("t", "y", 2);
            g.AgregarArista("y", "t", 3); g.AgregarArista("y", "x", 9); g.AgregarArista("y", "z", 2);
            g.AgregarArista("x", "z", 4);
            g.AgregarArista("z", "x", 6); g.AgregarArista("z", "s", 7);
            return g;
        }

        [TestMethod]
        public void CP32_Dijkstra_CalculaDistanciasMinimasCorrectas()
        {
            var g = GrafoClasico();
            var r = AlgoritmoDijkstra.Ejecutar(g, g.ObtenerIndice("s"));
            CollectionAssert.AreEqual(new double[] { 0, 8, 9, 5, 7 }, r.Distancias);
            Assert.AreEqual(5, r.Traza.Cantidad, "Cada vértice se fija exactamente una vez.");
            Assert.AreEqual(g.ObtenerIndice("s"), r.Traza[0].VerticeFijado);
        }

        [TestMethod]
        public void CP33_ReconstruccionRecursiva_DevuelveCaminoEnOrden()
        {
            var g = GrafoClasico();
            var r = AlgoritmoDijkstra.Ejecutar(g, g.ObtenerIndice("s"));
            var camino = ReconstruccionRuta.Reconstruir(r, g.ObtenerIndice("x"));
            var ids = new string[camino.Cantidad];
            for (int i = 0; i < ids.Length; i++) ids[i] = g.ObtenerId(camino[i]);
            CollectionAssert.AreEqual(new[] { "s", "y", "t", "x" }, ids); // 5 + 3 + 1 = 9
        }

        [TestMethod]
        public void CP34_Dijkstra_DestinoInalcanzable_DevuelveInfinitoYCaminoVacio()
        {
            var g = new GrafoPonderado<string>();
            g.AgregarVertice("A", "A"); g.AgregarVertice("B", "B"); g.AgregarVertice("Aislado", "C");
            g.AgregarArista("A", "B", 2);
            var r = AlgoritmoDijkstra.Ejecutar(g, 0);
            Assert.IsFalse(r.EsAlcanzable(2));
            Assert.IsTrue(double.IsPositiveInfinity(r.Distancias[2]));
            Assert.AreEqual(0, ReconstruccionRuta.Reconstruir(r, 2).Cantidad);
        }

        [TestMethod]
        public void CP35_Dijkstra_OrigenIgualADestinoYOrigenInvalido()
        {
            var g = GrafoClasico();
            var r = AlgoritmoDijkstra.Ejecutar(g, 0);
            var camino = ReconstruccionRuta.Reconstruir(r, 0);
            Assert.AreEqual(1, camino.Cantidad);
            Assert.AreEqual(0, r.Distancias[0]);
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => AlgoritmoDijkstra.Ejecutar(g, 99));
        }

        [TestMethod]
        public void CP36_Dijkstra_CoincideConFuerzaBrutaEnGrafosAleatorios()
        {
            var rnd = new Random(11);
            for (int prueba = 0; prueba < 20; prueba++)
            {
                int n = 30;
                var g = new GrafoPonderado<int>();
                for (int i = 0; i < n; i++) g.AgregarVertice("v" + i, i);
                for (int k = 0; k < 80; k++)
                {
                    int a = rnd.Next(n), b = rnd.Next(n);
                    if (a != b) g.AgregarArista(a, b, rnd.Next(1, 20));
                }
                var r = AlgoritmoDijkstra.Ejecutar(g, 0, registrarTraza: false);
                var bf = BellmanFord(g, 0);
                for (int v = 0; v < n; v++) Assert.AreEqual(bf[v], r.Distancias[v], 1e-9);
            }
        }

        /// <summary>Referencia independiente: Bellman-Ford O(V·E), solo para validar Dijkstra.</summary>
        private static double[] BellmanFord(GrafoPonderado<int> g, int origen)
        {
            var d = new double[g.CantidadVertices];
            for (int i = 0; i < d.Length; i++) d[i] = double.PositiveInfinity;
            d[origen] = 0;
            for (int it = 0; it < d.Length - 1; it++)
                for (int u = 0; u < d.Length; u++)
                    foreach (var a in g.Vecinos(u))
                        if (d[u] + a.Peso < d[a.Destino]) d[a.Destino] = d[u] + a.Peso;
            return d;
        }

        // ---------------------------- ORDENAMIENTOS ----------------------------

        private static readonly AlgoritmoOrdenamiento[] Todos =
            { AlgoritmoOrdenamiento.QuickSort, AlgoritmoOrdenamiento.MergeSort, AlgoritmoOrdenamiento.HeapSort, AlgoritmoOrdenamiento.Insercion };

        private static void VerificarContraOraculo(int[] datos)
        {
            var esperado = (int[])datos.Clone();
            Array.Sort(esperado); // oráculo de verificación (no se usa en el sistema)
            foreach (var algoritmo in Todos)
            {
                var copia = (int[])datos.Clone();
                SelectorOrdenamiento.Ordenar(algoritmo, copia, (a, b) => a.CompareTo(b));
                CollectionAssert.AreEqual(esperado, copia, $"{algoritmo} falló con n = {datos.Length}");
            }
        }

        [TestMethod]
        public void CP37_Ordenamientos_DatosAleatorios()
        {
            var rnd = new Random(5);
            foreach (int n in new[] { 2, 17, 100, 5_000 })
            {
                var datos = new int[n];
                for (int i = 0; i < n; i++) datos[i] = rnd.Next(-10_000, 10_000);
                VerificarContraOraculo(datos);
            }
        }

        [TestMethod]
        public void CP38_Ordenamientos_CasosDeBorde()
        {
            VerificarContraOraculo(Array.Empty<int>());
            VerificarContraOraculo(new[] { 42 });
            var ordenado = new int[3_000]; for (int i = 0; i < ordenado.Length; i++) ordenado[i] = i;
            VerificarContraOraculo(ordenado);
            var inverso = new int[3_000]; for (int i = 0; i < inverso.Length; i++) inverso[i] = -i;
            VerificarContraOraculo(inverso);
            VerificarContraOraculo(new int[3_000]); // todos iguales
        }

        [TestMethod]
        public void CP39_QuickSort_ConMuchasClavesRepetidasNoSeDegrada()
        {
            // 200,000 elementos con solo 2 valores (como ordenar por urgencia). Un QuickSort de 2 vías haría ~n²/2 comparaciones.
            var rnd = new Random(1);
            var datos = new int[200_000];
            for (int i = 0; i < datos.Length; i++) datos[i] = rnd.Next(2);
            long comparaciones = 0;
            Ordenamientos.QuickSort(datos, (a, b) => { comparaciones++; return a.CompareTo(b); });
            Assert.IsTrue(Ordenamientos.EstaOrdenado(datos, (a, b) => a.CompareTo(b)));
            Assert.IsTrue(comparaciones < 2_000_000, $"Comparaciones: {comparaciones:N0}");
        }

        [TestMethod]
        public void CP40_MergeSort_EsEstable()
        {
            var datos = new (int Clave, int Orden)[1000];
            var rnd = new Random(9);
            for (int i = 0; i < datos.Length; i++) datos[i] = (rnd.Next(10), i);
            Ordenamientos.MergeSort(datos, (a, b) => a.Clave.CompareTo(b.Clave));
            for (int i = 1; i < datos.Length; i++)
                if (datos[i - 1].Clave == datos[i].Clave) Assert.IsTrue(datos[i - 1].Orden < datos[i].Orden);
        }

        [TestMethod]
        public void CP41_Ordenamientos_ArgumentosNulos_Lanzan()
        {
            Assert.ThrowsException<ArgumentNullException>(() => Ordenamientos.QuickSort<int>(null!, (a, b) => 0));
            Assert.ThrowsException<ArgumentNullException>(() => Ordenamientos.HeapSort(new int[1], null!));
        }

        // ---------------------------- BÚSQUEDAS ----------------------------

        [TestMethod]
        public void CP42_BusquedaBinaria_EncuentraYNoEncuentra()
        {
            var datos = new[] { 2, 4, 6, 8, 10, 12 };
            Func<int, int, int> cmp = (x, k) => x.CompareTo(k);
            for (int i = 0; i < datos.Length; i++) Assert.AreEqual(i, Busquedas.Binaria(datos, datos[i], cmp));
            Assert.AreEqual(-1, Busquedas.Binaria(datos, 7, cmp));
            Assert.AreEqual(-1, Busquedas.Binaria(datos, 1, cmp));
            Assert.AreEqual(-1, Busquedas.Binaria(datos, 13, cmp));
            Assert.AreEqual(-1, Busquedas.Binaria(Array.Empty<int>(), 1, cmp));
        }

        [TestMethod]
        public void CP43_BusquedaSecuencial_PrimerCoincidencia()
        {
            var datos = new[] { 5, 3, 5, 1 };
            Assert.AreEqual(0, Busquedas.Secuencial(datos, x => x == 5));
            Assert.AreEqual(3, Busquedas.Secuencial(datos, x => x == 1));
            Assert.AreEqual(-1, Busquedas.Secuencial(datos, x => x == 9));
        }
    }
}
