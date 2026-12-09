using Logistica.Dominio;
using Logistica.Servicios;

namespace Logistica.Pruebas.Unitarias
{
    /// <summary>
    /// Seguimiento de la flota (CP104 en adelante): posición de cada camión sobre su ruta, si puede o no hacer envíos
    /// según su estado, y el desvío a un almacén elegido para recargar y seguir con la ruta.
    /// </summary>
    [TestClass]
    public class PruebasSeguimientoFlota
    {
        private static int _consecutivo = 5000;

        private static SistemaLogistico Demo()
        {
            ConfiguracionSistema.RestablecerValoresPorOmision();
            return SistemaLogistico.CrearDemo(bufferEstatico: false);
        }

        private static Pedido Reg(SistemaLogistico s, string destino, string? origen = null, double peso = 2) =>
            s.RegistrarPedido("CLI-001", peso, 10, 10, 10, "Paquete " + (++_consecutivo), destino, TipoServicio.Estandar, origen);

        /// <summary>Un camión de ALM-01 cargado con un pedido a «destino» y ya despachado.</summary>
        private static (SistemaLogistico s, Vehiculo v, SeguimientoRuta seg) EnRuta(params string[] destinos)
        {
            var s = Demo();
            foreach (var d in destinos) Reg(s, d);
            s.ProcesarRecepcion();
            s.AsignarCarga(destinos.Length, out _, placa: "CZL-V01");
            s.DespacharVehiculo("CZL-V01");
            Assert.IsTrue(s.ObtenerSeguimiento("CZL-V01", out var seg));
            return (s, s.ObtenerVehiculo("CZL-V01"), seg);
        }

        [TestMethod]
        public void CP104_Seguimiento_AlSalirElCamionEstaEnSuAlmacenYEnRuta()
        {
            var (s, v, seg) = EnRuta("D-01");
            Assert.AreEqual(EstadoVehiculo.EnRuta, v.Estado);
            Assert.AreEqual("ALM-01", v.NodoActualId);
            Assert.AreEqual(0, seg.Indice);
            Assert.AreEqual(FaseRecorrido.Reparto, seg.Fase);
            Assert.AreEqual(0, seg.KmRecorridos, 1e-9);
            Assert.IsTrue(seg.TotalNodos >= 2);
        }

        [TestMethod]
        public void CP105_Seguimiento_AvanzaNodoPorNodoYNoPasaDelFinal()
        {
            var (s, v, seg) = EnRuta("D-01");
            for (int i = 1; i < seg.TotalNodos; i++)
            {
                var nodo = s.AvanzarVehiculo("CZL-V01");
                Assert.AreEqual(seg.Ruta.Paradas[i].Id, nodo.Id);
                Assert.AreEqual(nodo.Id, v.NodoActualId);
                Assert.AreEqual(i, seg.Indice);
            }
            Assert.IsTrue(seg.EnElFinal);
            Assert.AreEqual(100, seg.PorcentajeAvance, 1e-6);
            Assert.ThrowsException<InvalidOperationException>(() => s.AvanzarVehiculo("CZL-V01"), "ya está en el último nodo");
        }

        [TestMethod]
        public void CP106_Seguimiento_EntregarSoloDondeSeDebeYAlTerminarRegresaDisponible()
        {
            var (s, v, seg) = EnRuta("D-01");
            Assert.ThrowsException<InvalidOperationException>(() => s.EntregarEnNodoActual("CZL-V01"), "aún no llega a D-01");
            while (v.NodoActualId != "D-01") s.AvanzarVehiculo("CZL-V01");
            Assert.AreEqual(1, s.EntregarEnNodoActual("CZL-V01"));
            Assert.AreEqual(EstadoVehiculo.Disponible, v.Estado, "entregó lo último: termina la ruta");
            Assert.AreEqual("ALM-01", v.NodoActualId);
            Assert.IsFalse(s.ObtenerSeguimiento("CZL-V01", out _), "sin ruta activa no hay seguimiento");
        }

        [TestMethod]
        public void CP107_Seguimiento_DeshacerUnMovimientoLoDevuelveAlNodoAnterior()
        {
            var (s, v, seg) = EnRuta("D-01");
            string antes = v.NodoActualId;
            s.AvanzarVehiculo("CZL-V01");
            Assert.IsTrue(antes != v.NodoActualId, "debe haberse movido");
            s.Deshacer();
            Assert.AreEqual(antes, v.NodoActualId);
            Assert.AreEqual(0, seg.Indice);
        }

        [TestMethod]
        public void CP108_Envios_SegunElEstadoDelVehiculo()
        {
            var s = Demo();
            Assert.IsTrue(s.EvaluarEnvios("CZL-V01").Acepta, "disponible con espacio");
            s.EnviarAReparacion("CZL-V02");
            var rep = s.EvaluarEnvios("CZL-V02");
            Assert.IsFalse(rep.Acepta);
            Assert.IsTrue(rep.Motivo.Contains("reparación"));
            Reg(s, "D-01"); s.ProcesarRecepcion();
            s.AsignarCarga(1, out _, placa: "CZL-V01");
            s.DespacharVehiculo("CZL-V01");
            var ruta = s.EvaluarEnvios("CZL-V01");
            Assert.IsFalse(ruta.Acepta, "en ruta no acepta envíos nuevos");
            Assert.IsTrue(ruta.Motivo.Contains("ruta"));
        }

        [TestMethod]
        public void CP109_Recarga_DesviarseAUnAlmacenCargarYReanudarLaRuta()
        {
            var (s, v, seg) = EnRuta("D-01", "D-02");
            s.AvanzarVehiculo("CZL-V01");                       // ya salió del almacén
            var hojaAlmacen = s.DesviarAAlmacen("CZL-V01", "ALM-02");
            Assert.IsTrue(hojaAlmacen.EsAlcanzable);
            Assert.IsTrue(s.ObtenerSeguimiento("CZL-V01", out var desvio));
            Assert.AreEqual(FaseRecorrido.HaciaAlmacen, desvio.Fase);
            while (!v.EnRecarga) s.AvanzarVehiculo("CZL-V01");
            Assert.AreEqual("ALM-02", v.NodoActualId);
            Assert.AreEqual(FaseRecorrido.RecargandoEnAlmacen, desvio.Fase);
            Assert.IsTrue(s.EvaluarEnvios("CZL-V01").Acepta, "recargando en un almacén sí acepta envíos");
            Assert.ThrowsException<InvalidOperationException>(() => s.AvanzarVehiculo("CZL-V01"), "primero hay que reanudar");

            var nuevo = Reg(s, "D-03", origen: "ALM-02");
            s.ProcesarRecepcion();
            var cargados = s.CargarEnRecarga("CZL-V01", 5, out _);
            Assert.AreEqual(1, cargados.Cantidad);
            Assert.AreEqual(EstadoPedido.Asignado, nuevo.Estado);

            var hoja = s.ReanudarRuta("CZL-V01");
            Assert.AreEqual("ALM-02", hoja.Origen.Id, "la nueva ruta sale del almacén de recarga");
            Assert.AreEqual(EstadoPedido.EnRuta, nuevo.Estado);
            Assert.IsFalse(v.EnRecarga);
            Assert.IsTrue(s.ObtenerSeguimiento("CZL-V01", out var nueva));
            Assert.AreEqual(FaseRecorrido.Reparto, nueva.Fase);
            Assert.AreEqual(0, nueva.Indice);
            Assert.AreEqual(3, v.Pedidos.Cantidad, "dos pendientes y uno recién cargado");
        }

        [TestMethod]
        public void CP110_Recarga_SoloSubePedidosDelAlmacenDondeEsta()
        {
            var (s, v, _) = EnRuta("D-01");
            s.DesviarAAlmacen("CZL-V01", "ALM-02");
            while (!v.EnRecarga) s.AvanzarVehiculo("CZL-V01");
            var deOtroAlmacen = Reg(s, "D-02", origen: "ALM-01");
            s.ProcesarRecepcion();
            Assert.IsFalse(v.PuedeCargar(deOtroAlmacen), "el pedido sale de ALM-01 y el camión está en ALM-02");
            var cargados = s.CargarEnRecarga("CZL-V01", 5, out _);
            Assert.AreEqual(0, cargados.Cantidad);
        }

        [TestMethod]
        public void CP111_Recarga_ValidacionesDeEstadoYDestino()
        {
            var s = Demo();
            Assert.ThrowsException<InvalidOperationException>(() => s.AvanzarVehiculo("CZL-V01"), "disponible: no hay recorrido");
            Assert.ThrowsException<InvalidOperationException>(() => s.DesviarAAlmacen("CZL-V01", "ALM-02"), "solo en ruta");
            Assert.ThrowsException<InvalidOperationException>(() => s.CargarEnRecarga("CZL-V01", 1, out _), "no está recargando");
            Assert.ThrowsException<InvalidOperationException>(() => s.ReanudarRuta("CZL-V01"), "no está recargando");
            Assert.ThrowsException<ArgumentException>(() => s.EvaluarEnvios("NO-EXISTE"));
            var (s2, _, _) = EnRuta("D-01");
            Assert.ThrowsException<ArgumentException>(() => s2.DesviarAAlmacen("CZL-V01", "D-01"), "D-01 no es un almacén");
        }

        [TestMethod]
        public void CP112_Recarga_DeshacerElDesvioRestauraLaRutaOriginal()
        {
            var (s, v, seg) = EnRuta("D-01");
            s.AvanzarVehiculo("CZL-V01");
            string nodo = v.NodoActualId;
            s.DesviarAAlmacen("CZL-V01", "ALM-02");
            s.Deshacer();
            Assert.IsTrue(s.ObtenerSeguimiento("CZL-V01", out var restaurado));
            Assert.AreSame(seg, restaurado);
            Assert.AreEqual(FaseRecorrido.Reparto, restaurado.Fase);
            Assert.AreEqual(nodo, v.NodoActualId);
        }
    }
}
