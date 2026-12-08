using Logistica.Dominio;
using Logistica.Estructuras;
using Logistica.Servicios;

namespace Logistica.Pruebas.Ejercicios
{
    /// <summary>
    /// Pruebas de los ejercicios de Sebastián (ver docs/EJERCICIOS.md): componentes conexas y domicilio más lejano.
    /// Las distancias esperadas se verificaron con un Dijkstra independiente.
    /// </summary>
    [TestClass]
    public class PruebasEjercicios
    {
        // ---------------- Ejercicio 1: ContarComponentesConexas ----------------

        [TestMethod]
        public void CP63_Componentes_GrafoVacioYVerticesSueltos()
        {
            var g = new GrafoPonderado<int>();
            Assert.AreEqual(0, g.ContarComponentesConexas(), "Un grafo sin vértices tiene 0 componentes.");
            g.AgregarVertice("A", 0);
            g.AgregarVertice("B", 0);
            g.AgregarVertice("C", 0);
            Assert.AreEqual(3, g.ContarComponentesConexas(), "Tres vértices sin aristas = 3 componentes.");
        }

        [TestMethod]
        public void CP64_Componentes_SeUnenAlAgregarAristas()
        {
            var g = new GrafoPonderado<int>();
            foreach (var id in new[] { "A", "B", "C", "D", "E" }) g.AgregarVertice(id, 0);
            g.AgregarArista("A", "B", 1);
            g.AgregarArista("C", "D", 1);
            Assert.AreEqual(3, g.ContarComponentesConexas(), "{A,B} {C,D} {E}");
            g.AgregarArista("B", "C", 1);
            Assert.AreEqual(2, g.ContarComponentesConexas(), "{A,B,C,D} {E}");
            g.AgregarArista("D", "E", 1);
            Assert.AreEqual(1, g.ContarComponentesConexas(), "Todo conectado.");
        }

        [TestMethod]
        public void CP65_Componentes_RedDeEjemploTieneDos()
        {
            var nodos = GeneradorDatos.CrearNodos();
            var ruteo = new ServicioRuteo(nodos, GeneradorDatos.CrearConexiones(nodos));
            // La red principal + el Rancho El Mirador (D-15), que no tiene tramos
            Assert.AreEqual(2, ruteo.Grafo.ContarComponentesConexas());
        }

        // ---------------- Ejercicio 2: DomicilioMasLejano ----------------

        [TestMethod]
        public void CP66_MasLejano_DesdeCadaAlmacen()
        {
            var nodos = GeneradorDatos.CrearNodos();
            var ruteo = new ServicioRuteo(nodos, GeneradorDatos.CrearConexiones(nodos));
            var desdeNorte = ruteo.DomicilioMasLejano("ALM-01");
            Assert.IsNotNull(desdeNorte);
            Assert.AreEqual("D-08", desdeNorte!.Id, "Desde el Centro Norte el peor tiempo es Fracc. Los Pinos (15.4 km); D-15 no cuenta: no es alcanzable.");
            Assert.AreEqual(15.4, ruteo.CalcularRuta("ALM-01", "D-08").DistanciaTotalKm, 1e-9);
            var desdeSur = ruteo.DomicilioMasLejano("ALM-02");
            Assert.AreEqual("D-04", desdeSur!.Id, "Desde el Centro Sur el más lejano es Col. Industrial (15.9 km).");
            Assert.AreEqual(15.9, ruteo.CalcularRuta("ALM-02", "D-04").DistanciaTotalKm, 1e-9);
        }

        [TestMethod]
        public void CP67_MasLejano_SoloCuentaDomiciliosAlcanzables()
        {
            var nodos = new ArregloDinamico<NodoDistribucion>();
            nodos.Agregar(new NodoDistribucion("ALM", "Almacén", TipoNodo.AlmacenCentral, "10000", 0, 0));
            nodos.Agregar(new NodoDistribucion("CA", "Acopio lejano", TipoNodo.CentroAcopio, "10001", 0, 0));
            nodos.Agregar(new NodoDistribucion("D1", "Casa cerca", TipoNodo.Domicilio, "10002", 0, 0));
            nodos.Agregar(new NodoDistribucion("D2", "Casa aislada", TipoNodo.Domicilio, "10003", 0, 0));
            var conexiones = new ArregloDinamico<ConexionVial>();
            conexiones.Agregar(new ConexionVial("ALM", "CA", 50));   // el más lejano, pero NO es domicilio
            conexiones.Agregar(new ConexionVial("ALM", "D1", 3));
            var ruteo = new ServicioRuteo(nodos, conexiones);
            Assert.AreEqual("D1", ruteo.DomicilioMasLejano("ALM")!.Id);

            var soloAislado = new ArregloDinamico<NodoDistribucion>();
            soloAislado.Agregar(nodos[0]);
            soloAislado.Agregar(nodos[3]);
            var sinCamino = new ServicioRuteo(soloAislado, new ArregloDinamico<ConexionVial>());
            Assert.IsNull(sinCamino.DomicilioMasLejano("ALM"), "Si ningún domicilio es alcanzable, devuelve null.");
        }
    }
}
