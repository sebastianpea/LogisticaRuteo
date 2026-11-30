using Logistica.Dominio;

namespace Logistica.Pruebas.Unitarias
{
    /// <summary>Validaciones de los TDAs del dominio (CP-44 a CP-50).</summary>
    [TestClass]
    public class PruebasDominio
    {
        private static Cliente ClienteDemo() => new Cliente("CLI-1", "Cliente Demo", "33 1234 5678", "Calle 1", "80100");

        private static Paquete PaqueteDemo(string guia, double peso = 2) =>
            new Paquete(guia, peso, 30, 20, 10, "Prueba", "80230", "D-03");

        [TestMethod]
        public void CP44_Guias_FormatoYDigitoVerificador()
        {
            var gen = new GeneradorGuias();
            string g1 = gen.Siguiente();
            Assert.AreEqual(12, g1.Length);
            Assert.IsTrue(g1.StartsWith("CZL-000001-"));
            Assert.IsTrue(GeneradorGuias.EsValida(g1));

            // Cambiar un solo dígito debe invalidar la guía
            char[] alterada = g1.ToCharArray();
            alterada[9] = alterada[9] == '1' ? '2' : '1';
            Assert.IsFalse(GeneradorGuias.EsValida(new string(alterada)));
            Assert.IsFalse(GeneradorGuias.EsValida("ABC-000001-0"));
            Assert.IsFalse(GeneradorGuias.EsValida(null));
        }

        [TestMethod]
        public void CP45_Paquete_RechazaDatosInvalidos()
        {
            string guia = GeneradorGuias.Formatear(1);
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => PaqueteDemo(guia, peso: 0));
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => PaqueteDemo(guia, peso: 71));
            Assert.ThrowsException<ArgumentException>(() => new Paquete(guia, 1, 10, 10, 10, "x", "8023", "D-03"));
            Assert.ThrowsException<ArgumentException>(() => new Paquete("MAL", 1, 10, 10, 10, "x", "80230", "D-03"));
        }

        [TestMethod]
        public void CP46_Paquete_PesoVolumetrico()
        {
            var p = new Paquete(GeneradorGuias.Formatear(2), 1, 50, 40, 30, "Caja", "80230", "D-03");
            Assert.AreEqual(12.0, p.PesoVolumetricoKg, 1e-9); // 60,000 cm³ / 5000
            Assert.AreEqual(12.0, p.PesoFacturableKg, 1e-9);
        }

        [TestMethod]
        public void CP47_Pedido_TransicionesValidasEInvalidas()
        {
            var pedido = new Pedido(ClienteDemo(), PaqueteDemo(GeneradorGuias.Formatear(3)), TipoServicio.Express, DateTime.Now);
            Assert.ThrowsException<InvalidOperationException>(() => pedido.CambiarEstado(EstadoPedido.Entregado));
            pedido.CambiarEstado(EstadoPedido.EnAlmacen);
            Assert.ThrowsException<InvalidOperationException>(() => pedido.CambiarEstado(EstadoPedido.Recibido));
            pedido.CambiarEstado(EstadoPedido.Cancelado);
            Assert.ThrowsException<InvalidOperationException>(() => pedido.CambiarEstado(EstadoPedido.EnAlmacen));
        }

        [TestMethod]
        public void CP48_Pedido_PrioridadExpressAntesQueEstandar()
        {
            var t = new DateTime(2026, 11, 1);
            var estandarViejo = new Pedido(ClienteDemo(), PaqueteDemo(GeneradorGuias.Formatear(4)), TipoServicio.Estandar, t);
            var expressNuevo = new Pedido(ClienteDemo(), PaqueteDemo(GeneradorGuias.Formatear(5)), TipoServicio.Express, t.AddDays(1));
            var expressViejo = new Pedido(ClienteDemo(), PaqueteDemo(GeneradorGuias.Formatear(6)), TipoServicio.Express, t);
            Assert.IsTrue(Pedido.CompararPorPrioridad(expressNuevo, estandarViejo) < 0);
            Assert.IsTrue(Pedido.CompararPorPrioridad(expressViejo, expressNuevo) < 0);
        }

        [TestMethod]
        public void CP49_Vehiculo_RespetaCapacidad()
        {
            var v = new Vehiculo("V-1", "Prueba", 10);
            var ligero = new Pedido(ClienteDemo(), PaqueteDemo(GeneradorGuias.Formatear(7), 6), TipoServicio.Estandar, DateTime.Now);
            var pesado = new Pedido(ClienteDemo(), PaqueteDemo(GeneradorGuias.Formatear(8), 6), TipoServicio.Estandar, DateTime.Now);
            ligero.CambiarEstado(EstadoPedido.EnAlmacen);
            pesado.CambiarEstado(EstadoPedido.EnAlmacen);
            v.Cargar(ligero);
            Assert.AreEqual(EstadoPedido.Asignado, ligero.Estado);
            Assert.AreEqual("V-1", ligero.PlacaVehiculo);
            Assert.IsFalse(v.PuedeCargar(pesado));
            Assert.ThrowsException<InvalidOperationException>(() => v.Cargar(pesado));
            Assert.IsTrue(v.Descargar(ligero));
            Assert.AreEqual(0, v.CargaKg, 1e-9);
        }

        [TestMethod]
        public void CP50_Cliente_ValidaTelefonoYCodigoPostal()
        {
            Assert.ThrowsException<ArgumentException>(() => new Cliente("C", "N", "123", "Dir", "80100"));
            Assert.ThrowsException<ArgumentException>(() => new Cliente("C", "N", "3312345678", "Dir", "8O100")); // letra O
            Assert.ThrowsException<ArgumentException>(() => new Cliente("C", "", "3312345678", "Dir", "80100"));
            Assert.AreEqual("3312345678", ClienteDemo().Telefono);
        }
    }
}
