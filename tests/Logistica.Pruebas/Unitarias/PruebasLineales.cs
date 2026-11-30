using Logistica.Estructuras;

namespace Logistica.Pruebas.Unitarias
{
    /// <summary>Pruebas unitarias de las estructuras lineales (CP-01 a CP-14).</summary>
    [TestClass]
    public class PruebasLineales
    {
        // ---------------------------- PILA ----------------------------

        [TestMethod]
        public void CP01_Pila_RespetaOrdenLIFO()
        {
            var pila = new Pila<int>();
            for (int i = 1; i <= 5; i++) pila.Apilar(i);
            Assert.AreEqual(5, pila.Cima());
            for (int esperado = 5; esperado >= 1; esperado--) Assert.AreEqual(esperado, pila.Desapilar());
            Assert.IsTrue(pila.EstaVacia);
        }

        [TestMethod]
        public void CP02_Pila_Vacia_LanzaAlDesapilarYConsultarCima()
        {
            var pila = new Pila<string>();
            Assert.ThrowsException<EstructuraVaciaException>(() => pila.Desapilar());
            Assert.ThrowsException<EstructuraVaciaException>(() => pila.Cima());
            Assert.IsFalse(pila.IntentarDesapilar(out _));
        }

        [TestMethod]
        public void CP03_Pila_ConCapacidad_LanzaDesbordamiento()
        {
            var pila = new Pila<int>(capacidadMaxima: 3);
            pila.Apilar(1); pila.Apilar(2); pila.Apilar(3);
            Assert.IsTrue(pila.EstaLlena);
            var ex = Assert.ThrowsException<DesbordamientoException>(() => pila.Apilar(4));
            Assert.AreEqual(3, ex.Capacidad);
            Assert.AreEqual(3, pila.Cantidad, "La pila no debe cambiar tras un desbordamiento.");
        }

        [TestMethod]
        public void CP04_Pila_Limpiar_DejaLaPilaReutilizable()
        {
            var pila = new Pila<int>();
            for (int i = 0; i < 1000; i++) pila.Apilar(i);
            pila.Limpiar();
            Assert.AreEqual(0, pila.Cantidad);
            pila.Apilar(42);
            Assert.AreEqual(42, pila.Desapilar());
        }

        // ---------------------------- COLA CIRCULAR (buffer estático) ----------------------------

        [TestMethod]
        public void CP05_ColaCircular_FIFO_YDaLaVuelta()
        {
            var cola = new ColaCircular<int>(3);
            cola.Encolar(1); cola.Encolar(2); cola.Encolar(3);
            Assert.AreEqual(1, cola.Desencolar());
            cola.Encolar(4); // ocupa la posición 0 otra vez (vuelta del arreglo)
            Assert.AreEqual(2, cola.Desencolar());
            Assert.AreEqual(3, cola.Desencolar());
            Assert.AreEqual(4, cola.Desencolar());
            Assert.IsTrue(cola.EstaVacio);
        }

        [TestMethod]
        public void CP06_ColaCircular_Llena_LanzaDesbordamiento()
        {
            var cola = new ColaCircular<int>(2);
            cola.Encolar(1); cola.Encolar(2);
            Assert.ThrowsException<DesbordamientoException>(() => cola.Encolar(3));
        }

        [TestMethod]
        public void CP07_ColaCircular_Vacia_LanzaSubdesbordamiento()
        {
            var cola = new ColaCircular<int>(2);
            Assert.ThrowsException<EstructuraVaciaException>(() => cola.Desencolar());
            Assert.ThrowsException<EstructuraVaciaException>(() => cola.Frente());
        }

        [TestMethod]
        public void CP08_ColaCircular_CapacidadInvalida_Lanza()
        {
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => new ColaCircular<int>(0));
        }

        // ---------------------------- COLA ENLAZADA (buffer dinámico) ----------------------------

        [TestMethod]
        public void CP09_ColaEnlazada_CreceSinDesbordarse()
        {
            var cola = new ColaEnlazada<int>();
            for (int i = 0; i < 100_000; i++) cola.Encolar(i);
            Assert.IsFalse(cola.EstaLleno);
            Assert.AreEqual(0, cola.Frente());
            for (int i = 0; i < 100_000; i++) Assert.AreEqual(i, cola.Desencolar());
            Assert.ThrowsException<EstructuraVaciaException>(() => cola.Desencolar());
        }

        // ---------------------------- COLA DE PRIORIDAD (montículo) ----------------------------

        [TestMethod]
        public void CP10_ColaPrioridad_ExtraeEnOrdenConDatosAleatorios()
        {
            var rnd = new Random(7);
            var cola = new ColaPrioridad<int>((a, b) => a.CompareTo(b));
            var referencia = new int[10_000];
            for (int i = 0; i < referencia.Length; i++)
            {
                referencia[i] = rnd.Next(-1000, 1000);
                cola.Encolar(referencia[i]);
                if (i % 997 == 0) Assert.IsTrue(cola.CumplePropiedadDeMonticulo());
            }
            Array.Sort(referencia); // Array.Sort solo se usa aquí como "oráculo" para verificar
            foreach (int esperado in referencia) Assert.AreEqual(esperado, cola.Desencolar());
        }

        [TestMethod]
        public void CP11_ColaPrioridad_EsEstableAIgualPrioridad()
        {
            // (prioridad, orden de llegada): a igual prioridad debe salir primero el que llegó antes
            var cola = new ColaPrioridad<(int Prioridad, string Nombre)>((a, b) => a.Prioridad.CompareTo(b.Prioridad));
            cola.Encolar((1, "estandar-A"));
            cola.Encolar((0, "express-A"));
            cola.Encolar((1, "estandar-B"));
            cola.Encolar((0, "express-B"));
            Assert.AreEqual("express-A", cola.Desencolar().Nombre);
            Assert.AreEqual("express-B", cola.Desencolar().Nombre);
            Assert.AreEqual("estandar-A", cola.Desencolar().Nombre);
            Assert.AreEqual("estandar-B", cola.Desencolar().Nombre);
        }

        [TestMethod]
        public void CP12_ColaPrioridad_Vacia_Lanza()
        {
            var cola = new ColaPrioridad<int>((a, b) => a.CompareTo(b));
            Assert.ThrowsException<EstructuraVaciaException>(() => cola.Desencolar());
            Assert.ThrowsException<EstructuraVaciaException>(() => cola.VerFrente());
            Assert.IsFalse(cola.IntentarDesencolar(out _));
        }

        [TestMethod]
        public void CP13_ColaPrioridad_OrdenDeSalidaNoModificaLaCola()
        {
            var cola = new ColaPrioridad<int>((a, b) => a.CompareTo(b));
            foreach (int x in new[] { 5, 3, 8, 1 }) cola.Encolar(x);
            var orden = cola.ObtenerEnOrdenDeSalida();
            CollectionAssert.AreEqual(new[] { 1, 3, 5, 8 }, orden);
            Assert.AreEqual(4, cola.Cantidad);
            Assert.AreEqual(1, cola.VerFrente());
        }

        // ---------------------------- LISTA ENLAZADA Y ARREGLO DINÁMICO ----------------------------

        [TestMethod]
        public void CP14_ListaEnlazada_EliminarCabezaMedioYCola()
        {
            var lista = new ListaEnlazada<int>();
            foreach (int x in new[] { 1, 2, 3, 4 }) lista.AgregarAlFinal(x);
            Assert.IsTrue(lista.Eliminar(x => x == 1)); // cabeza
            Assert.IsTrue(lista.Eliminar(x => x == 3)); // medio
            Assert.IsTrue(lista.Eliminar(x => x == 4)); // cola
            Assert.IsFalse(lista.Eliminar(x => x == 99));
            lista.AgregarAlFinal(5); // la referencia a la cola debe seguir siendo correcta
            CollectionAssert.AreEqual(new[] { 2, 5 }, lista.ToArray());
        }

        [TestMethod]
        public void CP15_ArregloDinamico_CreceYValidaIndices()
        {
            var arreglo = new ArregloDinamico<int>(2);
            for (int i = 0; i < 1000; i++) arreglo.Agregar(i);
            Assert.AreEqual(1000, arreglo.Cantidad);
            Assert.IsTrue(arreglo.Capacidad >= 1000);
            Assert.AreEqual(999, arreglo[999]);
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => arreglo[1000]);
            arreglo.EliminarEn(0);
            Assert.AreEqual(1, arreglo[0]);
        }
    }
}
