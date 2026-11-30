using Logistica.Dominio;
using Logistica.Estructuras;
using Logistica.Servicios;

namespace Logistica.Pruebas.Integracion
{
    /// <summary>
    /// Pruebas de integración y estrés sobre el sistema completo (CP-51 a CP-62):
    /// catálogo + buffer + cola de prioridad + flota + grafo + Dijkstra + pila de auditoría.
    /// </summary>
    [TestClass]
    public class PruebasIntegracion
    {
        private DateTime _ahora;

        /// <summary>Sistema de demostración con un reloj controlado (cada lectura avanza 1 minuto).</summary>
        private SistemaLogistico CrearSistema(bool bufferEstatico = true, int capacidadBuffer = 50)
        {
            _ahora = new DateTime(2026, 11, 27, 9, 0, 0);
            var nodos = GeneradorDatos.CrearNodos();
            var ruteo = new ServicioRuteo(nodos, GeneradorDatos.CrearConexiones(nodos));
            IBufferRecepcion<Pedido> buffer = bufferEstatico ? new ColaCircular<Pedido>(capacidadBuffer) : new ColaEnlazada<Pedido>();
            var sistema = new SistemaLogistico(ruteo, GeneradorDatos.CrearFlota(), buffer, GeneradorDatos.IdAlmacenCentral,
                                               () => _ahora = _ahora.AddMinutes(1));
            foreach (var c in GeneradorDatos.CrearClientes()) sistema.RegistrarCliente(c);
            return sistema;
        }

        [TestMethod]
        public void CP51_FlujoCompleto_RegistroDespachoRutaEntrega()
        {
            var s = CrearSistema();
            var p = s.RegistrarPedido("CLI-001", 3.5, 30, 20, 15, "Libros", "D-05", TipoServicio.Estandar);
            Assert.AreEqual(EstadoPedido.Recibido, p.Estado);
            Assert.IsTrue(s.BuscarPedido(p.Id, out var encontrado));
            Assert.AreSame(p, encontrado);

            Assert.AreEqual(1, s.ProcesarRecepcion());
            Assert.AreEqual(EstadoPedido.EnAlmacen, p.Estado);

            var asignaciones = s.AsignarCarga(10, out int sinCapacidad);
            Assert.AreEqual(1, asignaciones.Cantidad);
            Assert.AreEqual(0, sinCapacidad);
            Assert.AreEqual(EstadoPedido.Asignado, p.Estado);

            var hoja = s.DespacharVehiculo(p.PlacaVehiculo!);
            Assert.AreEqual(EstadoPedido.EnRuta, p.Estado);
            Assert.IsTrue(hoja.EsAlcanzable);
            Assert.AreEqual("ALM-01", hoja.Paradas[0].Id);
            Assert.AreEqual("ALM-01", hoja.Paradas[hoja.Paradas.Cantidad - 1].Id, "La ruta regresa al almacén.");
            Assert.AreEqual("D-05", hoja.PuntosEntrega[0].Id);

            s.ConfirmarEntrega(p.Id);
            Assert.AreEqual(EstadoPedido.Entregado, p.Estado);
        }

        [TestMethod]
        public void CP52_Despacho_ExpressSaleAntesQueEstandar()
        {
            var s = CrearSistema();
            var e1 = s.RegistrarPedido("CLI-001", 1, 10, 10, 10, "A", "D-01", TipoServicio.Estandar);
            var x1 = s.RegistrarPedido("CLI-002", 1, 10, 10, 10, "B", "D-02", TipoServicio.Express);
            var e2 = s.RegistrarPedido("CLI-003", 1, 10, 10, 10, "C", "D-03", TipoServicio.Estandar);
            var x2 = s.RegistrarPedido("CLI-004", 1, 10, 10, 10, "D", "D-04", TipoServicio.Express);
            s.ProcesarRecepcion();
            var orden = s.Despacho.ColaEnOrdenDeSalida();
            CollectionAssert.AreEqual(new[] { x1, x2, e1, e2 }, orden);
        }

        [TestMethod]
        public void CP53_Auditoria_DeshacerEnOrdenLIFO()
        {
            var s = CrearSistema();
            var p = s.RegistrarPedido("CLI-001", 2, 10, 10, 10, "A", "D-06", TipoServicio.Express);
            s.ProcesarRecepcion();
            s.AsignarCarga(1, out _);
            string placa = p.PlacaVehiculo!;
            s.DespacharVehiculo(placa);
            Assert.AreEqual(3, s.Auditoria.Cantidad); // alta, asignación, salida

            Assert.AreEqual(TipoOperacion.SalidaARuta, s.Deshacer()!.Operacion);
            Assert.AreEqual(EstadoPedido.Asignado, p.Estado);

            Assert.AreEqual(TipoOperacion.AsignacionVehiculo, s.Deshacer()!.Operacion);
            Assert.AreEqual(EstadoPedido.EnAlmacen, p.Estado);
            Assert.IsNull(p.PlacaVehiculo);
            Assert.AreEqual(0, s.Flota.Buscar(placa)!.CargaKg, 1e-9);
            Assert.AreSame(p, s.Despacho.VerSiguiente(), "El pedido vuelve a la cola de prioridad.");

            Assert.AreEqual(TipoOperacion.RegistroPedido, s.Deshacer()!.Operacion);
            Assert.IsFalse(s.BuscarPedido(p.Id, out _));
            Assert.IsNull(s.Deshacer(), "Pila vacía: no hay nada que deshacer.");
        }

        [TestMethod]
        public void CP54_Cancelacion_EliminacionPerezosaYDeshacer()
        {
            var s = CrearSistema();
            var a = s.RegistrarPedido("CLI-001", 1, 10, 10, 10, "A", "D-01", TipoServicio.Express);
            var b = s.RegistrarPedido("CLI-002", 1, 10, 10, 10, "B", "D-02", TipoServicio.Estandar);
            s.ProcesarRecepcion();
            s.CancelarPedido(a.Id);
            Assert.AreSame(b, s.Despacho.VerSiguiente(), "El cancelado se descarta al llegar al frente.");
            Assert.AreEqual(1, s.Despacho.ColaEnOrdenDeSalida().Length);

            s.Deshacer(); // revierte la cancelación
            Assert.AreEqual(EstadoPedido.EnAlmacen, a.Estado);
            Assert.AreSame(a, s.Despacho.VerSiguiente(), "Al deshacer, el express recupera su lugar.");
            Assert.AreEqual(2, s.Despacho.ColaEnOrdenDeSalida().Length, "Sin duplicados.");
        }

        [TestMethod]
        public void CP55_Cancelacion_DePedidoAsignado_LiberaCapacidad()
        {
            var s = CrearSistema();
            var p = s.RegistrarPedido("CLI-001", 20, 10, 10, 10, "A", "D-07", TipoServicio.Estandar);
            s.ProcesarRecepcion();
            s.AsignarCarga(1, out _);
            var v = s.Flota.Buscar(p.PlacaVehiculo!)!;
            Assert.AreEqual(20, v.CargaKg, 1e-9);
            s.CancelarPedido(p.Id);
            Assert.AreEqual(0, v.CargaKg, 1e-9);
            s.Deshacer();
            Assert.AreEqual(EstadoPedido.Asignado, p.Estado);
            Assert.AreEqual(20, v.CargaKg, 1e-9);
        }

        [TestMethod]
        public void CP56_NoSePuedeCancelarUnPedidoEnRuta()
        {
            var s = CrearSistema();
            var p = s.RegistrarPedido("CLI-001", 1, 10, 10, 10, "A", "D-09", TipoServicio.Estandar);
            s.ProcesarRecepcion();
            s.AsignarCarga(1, out _);
            s.DespacharVehiculo(p.PlacaVehiculo!);
            Assert.ThrowsException<InvalidOperationException>(() => s.CancelarPedido(p.Id));
        }

        [TestMethod]
        public void CP57_Ruteo_DomicilioSinAcceso_SeReportaYNoSaleARuta()
        {
            var s = CrearSistema();
            Assert.IsFalse(s.Ruteo.Grafo.EsConexo(), "La red de ejemplo incluye un domicilio aislado.");
            var hoja = s.Ruteo.CalcularRuta("ALM-01", GeneradorDatos.IdNodoAislado);
            Assert.IsFalse(hoja.EsAlcanzable);
            Assert.AreEqual(1, hoja.NoAlcanzables.Cantidad);

            var aislado = s.RegistrarPedido("CLI-001", 1, 10, 10, 10, "A", GeneradorDatos.IdNodoAislado, TipoServicio.Express);
            var normal = s.RegistrarPedido("CLI-002", 1, 10, 10, 10, "B", "D-01", TipoServicio.Express);
            s.ProcesarRecepcion();
            s.AsignarCarga(10, out _);
            Assert.AreEqual(aislado.PlacaVehiculo, normal.PlacaVehiculo);
            var reparto = s.DespacharVehiculo(normal.PlacaVehiculo!);
            Assert.AreEqual(EstadoPedido.EnRuta, normal.Estado);
            Assert.AreEqual(EstadoPedido.Asignado, aislado.Estado, "Sin camino, el pedido no sale.");
            Assert.AreEqual(1, reparto.NoAlcanzables.Cantidad);
        }

        [TestMethod]
        public void CP58_Ruteo_CerrarTramoRecalculaRuta()
        {
            var s = CrearSistema();
            var antes = s.Ruteo.CalcularRuta("ALM-01", "D-06");
            Assert.AreEqual(2, antes.Paradas.Cantidad, "Hay tramo directo ALM-01 → D-06.");
            Assert.IsTrue(s.Ruteo.CerrarTramo("ALM-01", "D-06"));
            var despues = s.Ruteo.CalcularRuta("ALM-01", "D-06");
            Assert.IsTrue(despues.EsAlcanzable);
            Assert.IsTrue(despues.DistanciaTotalKm > antes.DistanciaTotalKm);
            Assert.IsTrue(despues.Paradas.Cantidad > 2);
        }

        [TestMethod]
        public void CP59_Estres_5000PedidosConBufferEstaticoSinDesbordamiento()
        {
            var s = CrearSistema(bufferEstatico: true, capacidadBuffer: 50);
            var creados = s.GenerarPedidosAleatorios(5_000, semilla: 99);
            Assert.AreEqual(5_000, s.Catalogo.Cantidad);
            s.ProcesarRecepcion();
            Assert.AreEqual(5_000, s.Despacho.EnAlmacen);

            // La cola debe entregar todos los express antes que cualquier estándar
            var orden = s.Despacho.ColaEnOrdenDeSalida();
            bool yaHuboEstandar = false;
            foreach (var p in orden)
            {
                if (!p.EsExpress) yaHuboEstandar = true;
                else Assert.IsFalse(yaHuboEstandar, "Un express quedó detrás de un estándar.");
            }
            foreach (var p in creados) Assert.IsTrue(s.BuscarPedido(p.Id, out _));
        }

        [TestMethod]
        public void CP60_Estres_AsignacionNoExcedeCapacidadDeLaFlota()
        {
            var s = CrearSistema(bufferEstatico: false);
            s.GenerarPedidosAleatorios(3_000, semilla: 5);
            s.ProcesarRecepcion();
            s.AsignarCarga(int.MaxValue, out int sinCapacidad);
            foreach (var v in s.Flota.Vehiculos)
                Assert.IsTrue(v.CargaKg <= v.CapacidadKg + 1e-6, $"{v.Placa} excede su capacidad.");
            Assert.IsTrue(sinCapacidad > 0, "Con 3,000 pedidos la flota se llena y el resto espera.");
            Assert.AreEqual(sinCapacidad, s.Despacho.EnAlmacen, "Los que no cupieron regresan a la cola.");
        }

        [TestMethod]
        public void CP61_Catalogo_IndicesHashYArbolSonConsistentes()
        {
            var s = CrearSistema();
            var creados = s.GenerarPedidosAleatorios(1_000, semilla: 3);
            var ordenados = s.Catalogo.ListarOrdenados();
            Assert.AreEqual(1_000, ordenados.Cantidad);
            for (int i = 1; i < ordenados.Cantidad; i++)
                Assert.IsTrue(string.CompareOrdinal(ordenados[i - 1].Id, ordenados[i].Id) < 0);
            foreach (var p in creados)
            {
                Assert.IsTrue(s.Catalogo.BuscarEnArbol(p.Id, out var porArbol));
                Assert.IsTrue(s.Catalogo.BuscarSecuencial(p.Id, out var porSecuencial));
                Assert.AreSame(p, porArbol);
                Assert.AreSame(p, porSecuencial);
            }
            Assert.IsTrue(s.Catalogo.IndiceArbol.EsValido());
            var rango = s.Catalogo.BuscarRango(GeneradorGuias.Formatear(100), GeneradorGuias.Formatear(199));
            Assert.AreEqual(100, rango.Cantidad);
        }

        [TestMethod]
        public void CP62_Persistencia_GuardaYCargaPedidosPendientes()
        {
            var s = CrearSistema();
            var a = s.RegistrarPedido("CLI-001", 1, 10, 10, 10, "A", "D-01", TipoServicio.Express);
            s.RegistrarPedido("CLI-002", 2, 10, 10, 10, "B", "D-02", TipoServicio.Estandar);
            s.CancelarPedido(a.Id);
            string ruta = Path.Combine(Path.GetTempPath(), $"pedidos-{Guid.NewGuid():N}.json");
            try
            {
                ServicioPersistencia.Guardar(s, ruta);
                var otro = CrearSistema();
                var (importados, omitidos) = ServicioPersistencia.Cargar(otro, ruta);
                Assert.AreEqual(1, importados);
                Assert.AreEqual(1, omitidos, "El cancelado no se reimporta.");
                Assert.AreEqual(1, otro.Catalogo.Cantidad);
            }
            finally
            {
                File.Delete(ruta);
            }
        }
    }
}
