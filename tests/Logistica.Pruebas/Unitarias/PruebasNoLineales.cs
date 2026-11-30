using Logistica.Estructuras;

namespace Logistica.Pruebas.Unitarias
{
    /// <summary>Pruebas unitarias de Tabla Hash, ABB (AVL) y Grafo ponderado (CP-16 a CP-31).</summary>
    [TestClass]
    public class PruebasNoLineales
    {
        // ---------------------------- TABLA HASH ----------------------------

        [TestMethod]
        public void CP16_TablaHash_InsertaYBusca10000Claves()
        {
            var tabla = new TablaHash<string, int>(new FuncionHashFnv1a());
            for (int i = 0; i < 10_000; i++) tabla.Insertar($"CZL-{i:D6}", i);
            Assert.AreEqual(10_000, tabla.Cantidad);
            for (int i = 0; i < 10_000; i++)
            {
                Assert.IsTrue(tabla.Buscar($"CZL-{i:D6}", out int valor));
                Assert.AreEqual(i, valor);
            }
            Assert.IsFalse(tabla.Buscar("NO-EXISTE", out _));
        }

        [TestMethod]
        public void CP17_TablaHash_ClaveDuplicada_Lanza()
        {
            var tabla = new TablaHash<string, int>(new FuncionHashFnv1a());
            tabla.Insertar("A", 1);
            Assert.ThrowsException<ClaveDuplicadaException>(() => tabla.Insertar("A", 2));
            tabla.InsertarOActualizar("A", 3);
            Assert.IsTrue(tabla.Buscar("A", out int v));
            Assert.AreEqual(3, v);
        }

        [TestMethod]
        public void CP18_TablaHash_ColisionesForzadas_SeResuelvenPorEncadenamiento()
        {
            // Todas las claves caen en la misma cubeta: la tabla degenera a lista pero debe seguir siendo correcta
            var tabla = new TablaHash<string, int>(new FuncionHashConstante<string>());
            for (int i = 0; i < 500; i++) tabla.Insertar("k" + i, i);
            Assert.AreEqual(500, tabla.LongitudMaximaCadena());
            Assert.AreEqual(1, tabla.CubetasOcupadas());
            Assert.IsTrue(tabla.Eliminar("k250"));
            Assert.IsFalse(tabla.Contiene("k250"));
            Assert.IsTrue(tabla.Buscar("k499", out int v));
            Assert.AreEqual(499, v);
        }

        [TestMethod]
        public void CP19_TablaHash_RehashMantieneDatosYFactorDeCarga()
        {
            var tabla = new TablaHash<string, int>(new FuncionHashFnv1a(), capacidadInicial: 3);
            for (int i = 0; i < 5_000; i++)
            {
                tabla.Insertar("G" + i, i);
                Assert.IsTrue(tabla.FactorCarga <= 0.75 + 1e-9);
            }
            Assert.IsTrue(tabla.Rehashes > 0);
            for (int i = 0; i < 5_000; i++) Assert.IsTrue(tabla.Contiene("G" + i));
        }

        [TestMethod]
        public void CP20_TablaHash_FNV_DistribuyeBienGuiasConsecutivas()
        {
            var tabla = new TablaHash<string, int>(new FuncionHashFnv1a());
            for (int i = 0; i < 50_000; i++) tabla.Insertar($"CZL-{i:D6}-0", i);
            // Con α ≤ 0.75 y buena dispersión, ninguna cadena debería ser larga
            Assert.IsTrue(tabla.LongitudMaximaCadena() <= 10, $"Cadena máxima: {tabla.LongitudMaximaCadena()}");
        }

        [TestMethod]
        public void CP21_TablaHash_EliminarInexistente_DevuelveFalse()
        {
            var tabla = new TablaHash<string, int>(new FuncionHashFnv1a());
            Assert.IsFalse(tabla.Eliminar("X"));
            tabla.Insertar("X", 1);
            Assert.IsTrue(tabla.Eliminar("X"));
            Assert.AreEqual(0, tabla.Cantidad);
        }

        // ---------------------------- ABB (AVL) ----------------------------

        [TestMethod]
        public void CP22_ABB_InsercionOrdenadaNoDegenera()
        {
            // Peor caso de un ABB simple: claves en orden creciente. Con AVL la altura queda en O(log n).
            var arbol = new ArbolBinarioBusqueda<int, int>();
            const int n = 100_000;
            for (int i = 0; i < n; i++) arbol.Insertar(i, i);
            double cotaAvl = 1.45 * Math.Log2(n + 2);
            Assert.IsTrue(arbol.Altura <= cotaAvl, $"Altura {arbol.Altura} > {cotaAvl:0.0}");
            Assert.IsTrue(arbol.EsValido());
        }

        [TestMethod]
        public void CP23_ABB_InOrdenDevuelveClavesOrdenadas()
        {
            var arbol = new ArbolBinarioBusqueda<string, string>(StringComparer.Ordinal);
            foreach (var k in new[] { "M", "C", "X", "A", "E", "Z", "P" }) arbol.Insertar(k, k);
            CollectionAssert.AreEqual(new[] { "A", "C", "E", "M", "P", "X", "Z" }, arbol.RecorrerInOrden().ToArray());
        }

        [TestMethod]
        public void CP24_ABB_EliminaHojaUnHijoYDosHijos()
        {
            var arbol = new ArbolBinarioBusqueda<int, int>();
            foreach (int k in new[] { 50, 30, 70, 20, 40, 60, 80, 65 }) arbol.Insertar(k, k);
            Assert.IsTrue(arbol.Eliminar(20));  // hoja
            Assert.IsTrue(arbol.Eliminar(60));  // un hijo (65)
            Assert.IsTrue(arbol.Eliminar(50));  // dos hijos (raíz)
            Assert.IsFalse(arbol.Eliminar(999));
            Assert.IsTrue(arbol.EsValido());
            CollectionAssert.AreEqual(new[] { 30, 40, 65, 70, 80 }, arbol.RecorrerInOrden().ToArray());
            Assert.AreEqual(5, arbol.Cantidad);
        }

        [TestMethod]
        public void CP25_ABB_EliminacionMasivaAleatoriaMantieneBalance()
        {
            var rnd = new Random(3);
            var arbol = new ArbolBinarioBusqueda<int, int>();
            var claves = new int[20_000];
            for (int i = 0; i < claves.Length; i++) { claves[i] = i; arbol.Insertar(i, i); }
            for (int i = claves.Length - 1; i > 0; i--) { int j = rnd.Next(i + 1); (claves[i], claves[j]) = (claves[j], claves[i]); }
            for (int i = 0; i < 15_000; i++) Assert.IsTrue(arbol.Eliminar(claves[i]));
            Assert.AreEqual(5_000, arbol.Cantidad);
            Assert.IsTrue(arbol.EsValido());
        }

        [TestMethod]
        public void CP26_ABB_BusquedaPorRangoYTraza()
        {
            var arbol = new ArbolBinarioBusqueda<int, string>();
            for (int i = 1; i <= 15; i++) arbol.Insertar(i, "v" + i);
            CollectionAssert.AreEqual(new[] { "v5", "v6", "v7", "v8" }, arbol.BuscarRango(5, 8).ToArray());

            var camino = new ArregloDinamico<int>();
            Assert.IsTrue(arbol.BuscarConTraza(13, out string valor, camino));
            Assert.AreEqual("v13", valor);
            Assert.AreEqual(arbol.Raiz!.Clave, camino[0], "La traza empieza en la raíz.");
            Assert.IsTrue(camino.Cantidad <= arbol.Altura);
        }

        [TestMethod]
        public void CP27_ABB_ClaveDuplicadaYArbolVacio()
        {
            var arbol = new ArbolBinarioBusqueda<int, int>();
            Assert.ThrowsException<EstructuraVaciaException>(() => arbol.Minimo());
            arbol.Insertar(1, 1);
            Assert.ThrowsException<ClaveDuplicadaException>(() => arbol.Insertar(1, 2));
            Assert.AreEqual(1, arbol.Cantidad);
        }

        // ---------------------------- GRAFO PONDERADO ----------------------------

        [TestMethod]
        public void CP28_Grafo_DetectaGrafoNoConexo()
        {
            var grafo = new GrafoPonderado<string>();
            grafo.AgregarVertice("A", "A");
            grafo.AgregarVertice("B", "B");
            grafo.AgregarVertice("C", "C"); // aislado
            grafo.AgregarArista("A", "B", 1);
            Assert.IsFalse(grafo.EsConexo());
            Assert.AreEqual(2, grafo.ContarAlcanzables(0));
            grafo.AgregarArista("B", "C", 2);
            Assert.IsTrue(grafo.EsConexo());
        }

        [TestMethod]
        public void CP29_Grafo_RechazaPesosNegativosLazosYDuplicados()
        {
            var grafo = new GrafoPonderado<int>();
            grafo.AgregarVertice("A", 1);
            grafo.AgregarVertice("B", 2);
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => grafo.AgregarArista("A", "B", -5));
            Assert.ThrowsException<ArgumentException>(() => grafo.AgregarArista(0, 0, 1));
            Assert.ThrowsException<ClaveDuplicadaException>(() => grafo.AgregarVertice("A", 3));
            Assert.ThrowsException<KeyNotFoundException>(() => grafo.ObtenerIndice("Z"));
        }

        [TestMethod]
        public void CP30_Grafo_NoDirigidoCreaAmbosSentidosYEliminaArista()
        {
            var grafo = new GrafoPonderado<int>();
            int a = grafo.AgregarVertice("A", 0), b = grafo.AgregarVertice("B", 0);
            grafo.AgregarArista(a, b, 4.5);
            Assert.AreEqual(4.5, grafo.PesoEntre(a, b));
            Assert.AreEqual(4.5, grafo.PesoEntre(b, a));
            Assert.IsTrue(grafo.EliminarArista(a, b));
            Assert.IsTrue(double.IsPositiveInfinity(grafo.PesoEntre(b, a)));
            Assert.AreEqual(0, grafo.CantidadAristas);
        }

        [TestMethod]
        public void CP31_Grafo_MatrizDeAdyacencia()
        {
            var grafo = new GrafoPonderado<int>(esDirigido: true);
            grafo.AgregarVertice("A", 0); grafo.AgregarVertice("B", 0);
            grafo.AgregarArista(0, 1, 3);
            var m = grafo.ObtenerMatrizAdyacencia();
            Assert.AreEqual(3, m[0, 1]);
            Assert.IsTrue(double.IsPositiveInfinity(m[1, 0]), "Dirigido: no hay arista de regreso.");
            Assert.AreEqual(0, m[0, 0]);
        }
    }
}
