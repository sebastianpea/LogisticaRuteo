using Logistica.Algoritmos;
using Logistica.Dominio;
using Logistica.Estructuras;
using Logistica.Servicios;

namespace Logistica.Pruebas.Unitarias
{
    /// <summary>
    /// Segunda ronda de pruebas (CP68 en adelante): configuración, límites de peso y volumen, prioridad por carga especial,
    /// estados y ubicación de vehículos, dos almacenes, filtros por ruta, edición de la red, duplicados y JSON.
    /// Cada prueba restablece la configuración para no contaminar a las demás.
    /// </summary>
    [TestClass]
    public class PruebasNuevasFunciones
    {
        private static int _consecutivo;
        private static string Guia() => GeneradorGuias.Formatear(++_consecutivo);

        private static SistemaLogistico Demo(bool estatico = false)
        {
            ConfiguracionSistema.RestablecerValoresPorOmision();
            return SistemaLogistico.CrearDemo(bufferEstatico: estatico);
        }

        private static Pedido Reg(SistemaLogistico s, string destino, string? origen = null, double peso = 1,
                                  TipoServicio servicio = TipoServicio.Estandar, string cliente = "CLI-001", string desc = "A",
                                  double l = 10, double a = 10, double h = 10) =>
            s.RegistrarPedido(cliente, peso, l, a, h, desc, destino, servicio, origen);

        private static string Temporal(string nombre) =>
            Path.Combine(Path.GetTempPath(), "logistica_pruebas_" + Guid.NewGuid().ToString("N"), nombre);

        // ============================== CONFIGURACIÓN Y LÍMITES ==============================

        [TestMethod]
        public void CP68_Paquete_RechazaExcesoDePesoLadoYVolumen()
        {
            ConfiguracionSistema.RestablecerValoresPorOmision();
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => new Paquete(Guia(), 70.01, 10, 10, 10, "x", "80230", "D-03"), "peso > 70 kg");
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => new Paquete(Guia(), 5, 300.5, 10, 10, "x", "80230", "D-03"), "lado > 300 cm");
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => new Paquete(Guia(), 5, 200, 100, 100, "x", "80230", "D-03"), "2 m³ > 1.5 m³");
            var limite = new Paquete(Guia(), 70, 150, 100, 100, "x", "80230", "D-03");           // justo 1.5 m³ y 70 kg: válido
            Assert.AreEqual(1_500_000, limite.VolumenCm3, 1e-6);
        }

        [TestMethod]
        public void CP69_Configuracion_ValidaYSeCargaDesdeJson()
        {
            Assert.ThrowsException<ArgumentException>(() => ConfiguracionSistema.Establecer(new ConfiguracionSistema { PesoMaximoPaqueteKg = -1 }));
            Assert.ThrowsException<ArgumentException>(() => ConfiguracionSistema.Establecer(new ConfiguracionSistema { TamanosBenchmark = Array.Empty<int>() }));
            Assert.ThrowsException<ArgumentException>(() => ConfiguracionSistema.Establecer(new ConfiguracionSistema { OcupacionRecomendadaSalidaPct = 120 }));

            string ruta = Temporal("config.json");
            try
            {
                ServicioConfiguracion.Guardar(new ConfiguracionSistema { PesoMaximoPaqueteKg = 20, TamanosBenchmark = new[] { 1000 } }, ruta);
                var leida = ServicioConfiguracion.Cargar(ruta);
                Assert.AreEqual(20, leida.PesoMaximoPaqueteKg);
                ConfiguracionSistema.Establecer(leida);
                Assert.ThrowsException<ArgumentOutOfRangeException>(() => new Paquete(Guia(), 25, 10, 10, 10, "x", "80230", "D-03"), "el nuevo límite de 20 kg se aplica");
                Assert.AreEqual(70, ServicioConfiguracion.Cargar(Path.Combine(Path.GetTempPath(), "no_existe.json")).PesoMaximoPaqueteKg, "sin archivo: valores por omisión");
                File.WriteAllText(ruta, "{ esto no es json");
                Assert.ThrowsException<System.Text.Json.JsonException>(() => ServicioConfiguracion.Cargar(ruta), "JSON dañado");
            }
            finally { ConfiguracionSistema.RestablecerValoresPorOmision(); Directory.Delete(Path.GetDirectoryName(ruta)!, true); }
        }

        [TestMethod]
        public void CP70_Prioridad_ExpressLuegoCargaEspecialLuegoAntiguedad()
        {
            var s = Demo();
            var ligeroViejo = Reg(s, "D-01", desc: "ligero viejo");
            var pesado = Reg(s, "D-02", peso: 35, desc: "pesado");                 // ≥ 30 kg
            var voluminoso = Reg(s, "D-03", peso: 2, l: 80, a: 60, h: 60, desc: "voluminoso"); // 288,000 cm³ ≥ 250,000
            var express = Reg(s, "D-04", servicio: TipoServicio.Express, desc: "express ligero");
            Assert.IsTrue(pesado.Paquete.EsPesado && !pesado.Paquete.EsVoluminoso);
            Assert.IsTrue(voluminoso.Paquete.EsVoluminoso && !voluminoso.Paquete.EsPesado);
            Assert.IsTrue(Pedido.CompararPorPrioridad(express, pesado) < 0, "Express va antes que cualquier estándar, aunque sea pesado");
            Assert.IsTrue(Pedido.CompararPorPrioridad(pesado, ligeroViejo) < 0, "A igual servicio, el pesado va antes que el ligero");
            Assert.IsTrue(Pedido.CompararPorPrioridad(voluminoso, ligeroViejo) < 0, "El voluminoso también");
            s.ProcesarRecepcion();
            var orden = s.Despacho.ColaEnOrdenDeSalida();
            Assert.AreSame(express, orden[0]);
            Assert.AreEqual(2, orden.Length - 2, "los dos pedidos de carga especial salen antes que el ligero");
            Assert.AreSame(ligeroViejo, orden[orden.Length - 1]);
        }

        // ============================== VEHÍCULOS ==============================

        [TestMethod]
        public void CP71_Vehiculo_EstadosYTransicionesInvalidas()
        {
            var s = Demo();
            var v = s.ObtenerVehiculo("CZL-V01");
            Assert.AreEqual(EstadoVehiculo.Disponible, v.Estado);
            Assert.ThrowsException<InvalidOperationException>(() => v.IniciarRuta(), "no sale a ruta vacío");
            Assert.ThrowsException<InvalidOperationException>(() => v.Habilitar(), "no está en reparación");
            Assert.ThrowsException<InvalidOperationException>(() => v.FinalizarRuta("ALM-01"), "no está en ruta");

            s.EnviarAReparacion("CZL-V01");
            Assert.AreEqual(EstadoVehiculo.EnReparacion, v.Estado);
            var p = Reg(s, "D-01"); s.ProcesarRecepcion();
            Assert.IsFalse(v.PuedeCargar(p), "un vehículo en reparación no carga");
            Assert.ThrowsException<InvalidOperationException>(() => v.Cargar(p));
            s.HabilitarVehiculo("CZL-V01");
            Assert.IsTrue(v.PuedeCargar(p));
        }

        [TestMethod]
        public void CP72_Vehiculo_NoMandaAReparacionConCargaNiEnRuta()
        {
            var s = Demo();
            Reg(s, "D-01"); s.ProcesarRecepcion();
            s.AsignarCarga(1, out _, placa: "CZL-V01");
            Assert.ThrowsException<InvalidOperationException>(() => s.EnviarAReparacion("CZL-V01"), "lleva un pedido");
            s.DespacharVehiculo("CZL-V01");
            Assert.ThrowsException<InvalidOperationException>(() => s.EnviarAReparacion("CZL-V01"), "va en ruta");
            Assert.ThrowsException<InvalidOperationException>(() => s.ReubicarVehiculo("CZL-V01", "ALM-02"), "va en ruta");
            Assert.ThrowsException<ArgumentException>(() => s.EnviarAReparacion("NO-EXISTE"));
        }

        [TestMethod]
        public void CP73_Vehiculo_LaCapacidadDeVolumenLimitaAunqueElPesoCabe()
        {
            ConfiguracionSistema.RestablecerValoresPorOmision();
            var moto = new Vehiculo("M-X", "Moto", 25, "ALM-01");                  // 25 kg y 125,000 cm³ (25 × 5000)
            Assert.AreEqual(125_000, moto.CapacidadVolumenCm3, 1e-6);
            var s = Demo();
            var liviano = Reg(s, "D-01", peso: 1, l: 60, a: 50, h: 50);          // 150,000 cm³: ligero pero no cabe
            s.ProcesarRecepcion();
            Assert.IsTrue(liviano.Paquete.PesoKg <= moto.CapacidadKg);
            Assert.IsFalse(moto.PuedeCargar(liviano), "pesa poco pero ocupa demasiado volumen");
            var chico = Reg(s, "D-02", peso: 1, l: 30, a: 30, h: 30, desc: "chico");   // 27,000 cm³
            s.ProcesarRecepcion();
            moto.Cargar(chico);
            Assert.AreEqual(27_000, moto.VolumenCargadoCm3, 1e-6);
            Assert.AreEqual(21.6, moto.PorcentajeOcupacionVolumen, 1e-6);
            Assert.AreEqual(moto.PorcentajeOcupacionVolumen, moto.PorcentajeOcupacion, 1e-6, "la ocupación efectiva es la mayor entre peso (4%) y volumen");
        }

        [TestMethod]
        public void CP74_Flota_DisponiblesPorAlmacenYResumenDeUbicaciones()
        {
            var s = Demo();
            Assert.AreEqual(3, s.Flota.DisponiblesEn("ALM-01").Cantidad);
            Assert.AreEqual(3, s.Flota.DisponiblesEn("ALM-02").Cantidad);
            s.EnviarAReparacion("CZL-V01");
            Assert.AreEqual(2, s.Flota.DisponiblesEn("ALM-01").Cantidad, "el que está en el taller ya no se ofrece");
            var resumen = s.ResumenFlota();
            Assert.AreEqual(2, resumen.Cantidad);
            int totalNorte = 0;
            foreach (var r in resumen) if (r.UbicacionId == "ALM-01") { totalNorte = r.Total; Assert.AreEqual(1, r.EnReparacion); }
            Assert.AreEqual(3, totalNorte);
        }

        [TestMethod]
        public void CP75_Ruta_VehiculoSaleEnRutaYRegresaDisponibleAlEntregarElUltimo()
        {
            var s = Demo();
            var a = Reg(s, "D-01"); var b = Reg(s, "D-02", desc: "B"); s.ProcesarRecepcion();
            s.AsignarCarga(10, out _, placa: "CZL-V01");
            s.DespacharVehiculo("CZL-V01");
            var v = s.ObtenerVehiculo("CZL-V01");
            Assert.AreEqual(EstadoVehiculo.EnRuta, v.Estado);
            Assert.AreEqual(2, s.Flota.DisponiblesEn("ALM-01").Cantidad, "en ruta deja de estar disponible");
            Assert.ThrowsException<InvalidOperationException>(() => s.DespacharVehiculo("CZL-V01"), "ya va en ruta");
            Assert.ThrowsException<InvalidOperationException>(() => s.AsignarCarga(1, out _, placa: "CZL-V01"));

            s.ConfirmarEntrega(a.Id);
            Assert.AreEqual(EstadoVehiculo.EnRuta, v.Estado, "todavía falta una entrega");
            s.ConfirmarEntrega(b.Id);
            Assert.AreEqual(EstadoVehiculo.Disponible, v.Estado);
            Assert.AreEqual("ALM-01", v.UbicacionId, "regresa a su almacén");
            Assert.IsFalse(s.ObtenerRutaActiva("CZL-V01", out _));

            s.Deshacer(); // deshace la última entrega
            Assert.AreEqual(EstadoVehiculo.EnRuta, v.Estado, "al deshacer la última entrega vuelve a ir en ruta");
            Assert.AreEqual(EstadoPedido.EnRuta, b.Estado);
            Assert.IsTrue(s.ObtenerRutaActiva("CZL-V01", out _));
        }

        [TestMethod]
        public void CP76_Ruta_DeshacerLaSalidaDevuelveElVehiculoDisponible()
        {
            var s = Demo();
            var p = Reg(s, "D-06"); s.ProcesarRecepcion();
            s.AsignarCarga(1, out _, placa: "CZL-V02");
            s.DespacharVehiculo("CZL-V02");
            s.Deshacer();
            var v = s.ObtenerVehiculo("CZL-V02");
            Assert.AreEqual(EstadoVehiculo.Disponible, v.Estado);
            Assert.AreEqual(EstadoPedido.Asignado, p.Estado);
            Assert.AreEqual("ALM-01", v.UbicacionId);
        }

        [TestMethod]
        public void CP77_Reubicar_CambiaDeAlmacenYSePuedeDeshacer()
        {
            var s = Demo();
            s.ReubicarVehiculo("CZL-V01", "ALM-02");
            Assert.AreEqual("ALM-02", s.ObtenerVehiculo("CZL-V01").UbicacionId);
            Assert.AreEqual(4, s.Flota.DisponiblesEn("ALM-02").Cantidad);
            Assert.ThrowsException<ArgumentException>(() => s.ReubicarVehiculo("CZL-V02", "D-01"), "solo a almacenes");
            s.Deshacer();
            Assert.AreEqual("ALM-01", s.ObtenerVehiculo("CZL-V01").UbicacionId);
        }

        // ============================== DOS ALMACENES Y FILTROS ==============================

        [TestMethod]
        public void CP78_Almacenes_CadaPedidoVaAlBufferDeSuOrigen()
        {
            var s = Demo();
            Assert.AreEqual(2, s.Almacenes().Cantidad);
            Reg(s, "D-01", origen: "ALM-01"); Reg(s, "D-02", origen: "ALM-02", desc: "B"); Reg(s, "D-03", origen: "ALM-02", desc: "C");
            Assert.AreEqual(1, s.DespachoDe("ALM-01").EnBuffer);
            Assert.AreEqual(2, s.DespachoDe("ALM-02").EnBuffer);
            Assert.AreEqual(1, s.ProcesarRecepcion("ALM-01"));
            Assert.AreEqual(2, s.DespachoDe("ALM-02").EnBuffer, "procesar un almacén no toca al otro");
            Assert.AreEqual(3, s.TotalEnBuffer + s.TotalEnAlmacen);
            Assert.ThrowsException<ArgumentException>(() => s.DespachoDe("D-01"));
            Assert.ThrowsException<ArgumentException>(() => Reg(s, "D-04", origen: "D-01"), "el origen debe ser un almacén");
        }

        [TestMethod]
        public void CP79_Almacenes_LaCargaSoloUsaVehiculosDelAlmacenDeOrigen()
        {
            var s = Demo();
            var delSur = Reg(s, "D-09", origen: "ALM-02");
            s.ProcesarRecepcion();
            var asignaciones = s.AsignarCarga(5, out _, almacenId: "ALM-02");
            Assert.AreEqual(1, asignaciones.Cantidad);
            string placa = asignaciones[0].Vehiculo.Placa;
            Assert.IsTrue(placa == "CZL-C01" || placa == "CZL-V03" || placa == "CZL-M02", "salió de la flota del Centro Sur: " + placa);
            // Un pedido del Norte no puede cargarse en un vehículo del Sur
            var delNorte = Reg(s, "D-01", origen: "ALM-01", desc: "norte"); s.ProcesarRecepcion();
            Assert.IsFalse(s.ObtenerVehiculo("CZL-C01").PuedeCargar(delNorte));
            Assert.ThrowsException<InvalidOperationException>(() => s.AsignarCarga(1, out _, almacenId: "ALM-01", placa: "CZL-C01"));
        }

        [TestMethod]
        public void CP80_Filtros_SoloSuben_LosPaquetesQueVanPorLaRuta()
        {
            var s = Demo();
            // La ruta ALM-01 → D-03 pasa por CA-NTE (o D-13): calculamos qué nodos la forman
            var nodosRuta = s.Ruteo.NodosDeRuta("ALM-01", "D-03");
            Assert.IsTrue(nodosRuta.Cantidad >= 2);
            Assert.AreEqual("ALM-01", nodosRuta[0]);
            Assert.AreEqual("D-03", nodosRuta[nodosRuta.Cantidad - 1]);
            string intermedio = nodosRuta.Cantidad > 2 ? nodosRuta[1] : "";

            var enRuta = Reg(s, "D-03", origen: "ALM-01", desc: "destino final");
            var fuera = Reg(s, "D-11", origen: "ALM-01", desc: "otro lado");
            s.ProcesarRecepcion();
            var filtro = ServicioFiltros.PorRuta(s.Ruteo, "ALM-01", "D-03");
            Assert.IsTrue(filtro(enRuta));
            Assert.IsFalse(filtro(fuera));
            Assert.IsFalse(ServicioFiltros.PorRuta(s.Ruteo, "ALM-02", "D-03")(enRuta), "otro origen no cuenta");

            var asignaciones = s.AsignarCarga(10, out int sinCapacidad, almacenId: "ALM-01", filtro: filtro, placa: "CZL-V01");
            Assert.AreEqual(1, asignaciones.Cantidad);
            Assert.AreSame(enRuta, asignaciones[0].Pedido);
            Assert.AreEqual(0, sinCapacidad, "los excluidos por el filtro no cuentan como 'sin capacidad'");
            Assert.AreSame(fuera, s.Despacho.VerSiguiente(), "el que no va por la ruta sigue esperando en la cola");
            Assert.AreEqual(1, s.Despacho.ColaEnOrdenDeSalida().Length);
            Assert.IsNotNull(intermedio);
        }

        [TestMethod]
        public void CP81_Filtros_OrdenDeRutaYFiltrarLote()
        {
            var s = Demo();
            var ruteo = s.Ruteo;
            var lote = new[] { Reg(s, "D-03", desc: "final"), Reg(s, "D-11", desc: "fuera"), Reg(s, "D-03", desc: "otro") };
            var filtrados = ServicioFiltros.Filtrar(lote, ServicioFiltros.PorDestino("D-03"));
            Assert.AreEqual(2, filtrados.Length, "dos pedidos van a D-03");
            var orden = ServicioFiltros.OrdenDeRuta(ruteo, "ALM-01", "D-03");
            var copia = (Pedido[])lote.Clone();
            Ordenamientos.MergeSort(copia, orden);
            Assert.AreEqual("D-11", copia[copia.Length - 1].Paquete.NodoDestinoId, "lo que no va por la ruta queda al final");
            Assert.ThrowsException<ArgumentNullException>(() => ServicioFiltros.Filtrar(null!, _ => true));
        }

        // ============================== RED: ALTA Y BAJA ==============================

        [TestMethod]
        public void CP82_Grafo_EliminarVerticeReindexaYMantieneLasRutas()
        {
            var g = new GrafoPonderado<int>();
            foreach (var id in new[] { "A", "B", "C", "D" }) g.AgregarVertice(id, 0);
            g.AgregarArista("A", "B", 1); g.AgregarArista("B", "C", 2); g.AgregarArista("C", "D", 3); g.AgregarArista("A", "D", 10);
            Assert.AreEqual(4, g.CantidadAristas);
            g.EliminarVertice("B");
            Assert.AreEqual(3, g.CantidadVertices);
            Assert.AreEqual(2, g.CantidadAristas, "se fueron A-B y B-C");
            Assert.IsFalse(g.ExisteVertice("B"));
            Assert.AreEqual(1, g.ObtenerIndice("C"), "C ocupa ahora el índice 1");
            Assert.AreEqual(2, g.ObtenerIndice("D"));
            var r = AlgoritmoDijkstra.Ejecutar(g, g.ObtenerIndice("A"), false);
            Assert.AreEqual(10, r.Distancias[g.ObtenerIndice("D")], 1e-9, "la única ruta que queda es A-D directo");
            Assert.AreEqual(13, r.Distancias[g.ObtenerIndice("C")], 1e-9, "A-D-C");
            Assert.ThrowsException<KeyNotFoundException>(() => g.EliminarVertice("B"));
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => g.EliminarVertice(9));
        }

        [TestMethod]
        public void CP83_Grafo_ActualizarPesoYComponentes()
        {
            var g = new GrafoPonderado<int>();
            foreach (var id in new[] { "A", "B", "C" }) g.AgregarVertice(id, 0);
            g.AgregarArista("A", "B", 5);
            Assert.IsTrue(g.ActualizarPeso(0, 1, 2));
            Assert.AreEqual(2, g.PesoEntre(0, 1)); Assert.AreEqual(2, g.PesoEntre(1, 0), "no dirigido: ambos sentidos");
            Assert.IsFalse(g.ActualizarPeso(0, 2, 1), "no hay arista A-C");
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => g.ActualizarPeso(0, 1, -3));
            var etiquetas = g.EtiquetarComponentes(out int cantidad);
            Assert.AreEqual(2, cantidad);
            Assert.AreEqual(etiquetas[0], etiquetas[1]);
            Assert.IsTrue(etiquetas[2] != etiquetas[0]);
        }

        [TestMethod]
        public void CP84_Red_UnirUnVerticeAisladoYTramosInvalidos()
        {
            var s = Demo();
            Assert.AreEqual(2, s.Ruteo.ContarIslas(), "D-15 está aislado");
            var ruta0 = s.Ruteo.CalcularRuta("ALM-01", GeneradorDatos.IdNodoAislado);
            Assert.IsFalse(ruta0.EsAlcanzable);

            s.AgregarTramo("D-14", GeneradorDatos.IdNodoAislado, 4.5);
            Assert.AreEqual(1, s.Ruteo.ContarIslas(), "unir el vértice aislado deja una sola red");
            Assert.IsTrue(s.Ruteo.CalcularRuta("ALM-01", GeneradorDatos.IdNodoAislado).EsAlcanzable);

            Assert.ThrowsException<InvalidOperationException>(() => s.AgregarTramo("D-14", GeneradorDatos.IdNodoAislado, 1), "tramo repetido");
            Assert.ThrowsException<InvalidOperationException>(() => s.AgregarTramo(GeneradorDatos.IdNodoAislado, "D-14", 1), "también al revés");
            Assert.ThrowsException<ArgumentException>(() => s.AgregarTramo("D-01", "D-01", 1), "no se une un nodo consigo mismo");
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => s.AgregarTramo("D-01", "D-02", -2), "peso negativo");
            Assert.ThrowsException<KeyNotFoundException>(() => s.AgregarTramo("D-01", "X-99", 2), "nodo inexistente");

            s.Deshacer(); // deshace el último intento válido: la unión de D-15
            Assert.AreEqual(2, s.Ruteo.ContarIslas());
        }

        [TestMethod]
        public void CP85_Red_AltaDeNodoNuevoYBajaConAuditoria()
        {
            var s = Demo();
            int nodos = s.Ruteo.Grafo.CantidadVertices, tramos = s.Ruteo.Grafo.CantidadAristas;
            s.AgregarNodo(new NodoDistribucion("D-16", "Col. Nueva", TipoNodo.Domicilio, "80700", 400, 500));
            Assert.AreEqual(nodos + 1, s.Ruteo.Grafo.CantidadVertices);
            Assert.AreEqual(3, s.Ruteo.ContarIslas(), "el nodo nuevo nace aislado");
            Assert.ThrowsException<ClaveDuplicadaException>(() => s.AgregarNodo(new NodoDistribucion("D-16", "Otra", TipoNodo.Domicilio, "80700", 0, 0)));
            s.AgregarTramo("D-16", "ALM-02", 3.2);
            Assert.AreEqual(tramos + 1, s.Ruteo.Grafo.CantidadAristas);

            s.EliminarNodo("D-16");
            Assert.IsFalse(s.Ruteo.ExisteNodo("D-16"));
            Assert.AreEqual(tramos, s.Ruteo.Grafo.CantidadAristas);
            s.Deshacer(); // revierte la baja: vuelve el nodo con su tramo
            Assert.IsTrue(s.Ruteo.ExisteNodo("D-16"));
            Assert.AreEqual(3.2, s.Ruteo.DistanciaTramo("D-16", "ALM-02"), 1e-9);
            Assert.AreEqual(2, s.Ruteo.ContarIslas());
        }

        [TestMethod]
        public void CP86_Red_NoSeDaDeBajaUnNodoEnUso()
        {
            var s = Demo();
            var p = Reg(s, "D-05");
            Assert.ThrowsException<InvalidOperationException>(() => s.EliminarNodo("D-05"), "es destino de un pedido activo");
            Assert.ThrowsException<InvalidOperationException>(() => s.EliminarNodo("ALM-01"), "almacén predeterminado");
            Assert.ThrowsException<InvalidOperationException>(() => s.EliminarNodo("ALM-02"), "tiene vehículos estacionados");
            s.CancelarPedido(p.Id);
            s.EliminarNodo("D-05");                                   // ya no hay pedidos activos que lo usen
            Assert.IsFalse(s.Ruteo.ExisteNodo("D-05"));
            for (int i = 0; i < s.Flota.Vehiculos.Cantidad; i++)
                if (s.Flota.Vehiculos[i].UbicacionId == "ALM-02") s.ReubicarVehiculo(s.Flota.Vehiculos[i].Placa, "ALM-01");
            Reg(s, "D-01", origen: "ALM-02");
            Assert.ThrowsException<InvalidOperationException>(() => s.EliminarNodo("ALM-02"), "un pedido activo sale de él");
        }

        [TestMethod]
        public void CP87_Red_ActualizarTramoCambiaLaRutaYSeDeshace()
        {
            var s = Demo();
            double antes = s.Ruteo.CalcularRuta("ALM-01", "D-06").DistanciaTotalKm;
            s.ActualizarTramo("ALM-01", "D-06", 40);
            Assert.IsTrue(s.Ruteo.CalcularRuta("ALM-01", "D-06").DistanciaTotalKm < 40, "ahora conviene otro camino");
            Assert.AreEqual(40, s.Ruteo.DistanciaTramo("ALM-01", "D-06"), 1e-9);
            s.Deshacer();
            Assert.AreEqual(antes, s.Ruteo.CalcularRuta("ALM-01", "D-06").DistanciaTotalKm, 1e-9);
            Assert.ThrowsException<InvalidOperationException>(() => s.ActualizarTramo("D-01", "D-15", 3), "no hay tramo");
        }

        // ============================== DUPLICADOS ==============================

        [TestMethod]
        public void CP88_Duplicados_SeBloqueaElSegundoYSePermiteTrasCancelar()
        {
            var s = Demo();
            var primero = Reg(s, "D-01", peso: 2.5, desc: "Libros");
            var ex = Assert.ThrowsException<PedidoDuplicadoException>(() => Reg(s, "D-01", peso: 2.5, desc: "  libros "), "misma captura, otro formato de texto");
            Assert.AreEqual(primero.Id, ex.GuiaExistente);
            Assert.AreEqual(1, s.Catalogo.Cantidad, "queda solo uno");
            Reg(s, "D-01", peso: 2.5, desc: "Libros", servicio: TipoServicio.Express);   // distinto servicio: no es duplicado
            Reg(s, "D-01", peso: 2.6, desc: "Libros");                                    // distinto peso
            Reg(s, "D-01", peso: 2.5, desc: "Libros", origen: "ALM-02");                  // distinto origen
            Reg(s, "D-01", peso: 2.5, desc: "Libros", cliente: "CLI-002");                // distinto cliente
            Assert.AreEqual(5, s.Catalogo.Cantidad);
            s.CancelarPedido(primero.Id);
            Reg(s, "D-01", peso: 2.5, desc: "Libros");                                    // el anterior ya está cancelado: se puede repetir
            Assert.AreEqual(6, s.Catalogo.Cantidad);
        }

        [TestMethod]
        public void CP89_Duplicados_DepurarCancelaLasRepeticionesYDejaUno()
        {
            var s = Demo();
            ConfiguracionSistema.Establecer(new ConfiguracionSistema { BloquearPedidosDuplicados = false });
            var a = Reg(s, "D-02", desc: "Caja"); var b = Reg(s, "D-02", desc: "Caja"); var c = Reg(s, "D-02", desc: "Caja");
            var otro = Reg(s, "D-03", desc: "Caja");
            ConfiguracionSistema.Establecer(new ConfiguracionSistema());
            var canceladas = s.DepurarDuplicados();
            Assert.AreEqual(2, canceladas.Cantidad);
            Assert.AreEqual(EstadoPedido.Recibido, a.Estado, "se conserva el primero registrado");
            Assert.AreEqual(EstadoPedido.Cancelado, b.Estado); Assert.AreEqual(EstadoPedido.Cancelado, c.Estado);
            Assert.AreEqual(EstadoPedido.Recibido, otro.Estado);
            Assert.AreEqual(0, s.DepurarDuplicados().Cantidad, "una segunda depuración no encuentra nada");
            ConfiguracionSistema.RestablecerValoresPorOmision();
        }

        // ============================== JSON ==============================

        [TestMethod]
        public void CP90_Json_EscenarioIdaYVuelta()
        {
            var s = Demo();
            s.GenerarPedidosAleatorios(25, 7, repartirAlmacenes: true);
            s.AgregarNodo(new NodoDistribucion("D-16", "Col. Nueva", TipoNodo.Domicilio, "80700", 400, 500));
            s.AgregarTramo("D-16", "ALM-02", 3.2);
            s.EnviarAReparacion("CZL-V03");
            string ruta = Temporal("escenario.json");
            try
            {
                ServicioPersistencia.GuardarEscenario(s, ruta, "prueba");
                var (cargado, importacion) = ServicioPersistencia.CargarEscenario(ruta, bufferEstatico: false);
                Assert.AreEqual(s.Ruteo.Grafo.CantidadVertices, cargado.Ruteo.Grafo.CantidadVertices);
                Assert.AreEqual(s.Ruteo.Grafo.CantidadAristas, cargado.Ruteo.Grafo.CantidadAristas);
                Assert.AreEqual(s.Flota.Cantidad, cargado.Flota.Cantidad);
                Assert.AreEqual(EstadoVehiculo.EnReparacion, cargado.ObtenerVehiculo("CZL-V03").Estado);
                Assert.AreEqual("ALM-02", cargado.ObtenerVehiculo("CZL-C01").UbicacionId);
                Assert.AreEqual(s.Clientes.Cantidad, cargado.Clientes.Cantidad);
                Assert.AreEqual(25, importacion.Importados);
                Assert.AreEqual(0, importacion.Duplicados);
                Assert.AreEqual(25, cargado.Catalogo.Cantidad);
                Assert.AreEqual(2, cargado.Almacenes().Cantidad);
                Assert.AreEqual(s.TotalEnBuffer, cargado.TotalEnBuffer);
            }
            finally { Directory.Delete(Path.GetDirectoryName(ruta)!, true); }
        }

        [TestMethod]
        public void CP91_Json_ImportarPedidosDescartaDuplicadosYReportaInvalidos()
        {
            var s = Demo();
            string ruta = Temporal("pedidos.json");
            Directory.CreateDirectory(Path.GetDirectoryName(ruta)!);
            try
            {
                string bueno = "{\"Guia\":\"G1\",\"ClienteId\":\"CLI-001\",\"PesoKg\":2,\"LargoCm\":10,\"AnchoCm\":10,\"AltoCm\":10,\"Descripcion\":\"A\",\"OrigenId\":\"ALM-01\",\"NodoDestinoId\":\"D-01\",\"Servicio\":\"Estandar\",\"Estado\":\"Recibido\"}";
                string repetido = bueno.Replace("G1", "G2");
                string pesado = bueno.Replace("G1", "G3").Replace("\"PesoKg\":2", "\"PesoKg\":500");
                string clienteMalo = bueno.Replace("G1", "G4").Replace("CLI-001", "CLI-999");
                string cerrado = bueno.Replace("G1", "G5").Replace("Recibido", "Entregado");
                string servicioMalo = bueno.Replace("G1", "G6").Replace("Estandar", "Volando").Replace("\"PesoKg\":2", "\"PesoKg\":3");
                File.WriteAllText(ruta, $"[{bueno},{repetido},{pesado},{clienteMalo},{cerrado},{servicioMalo}]");

                var r = ServicioPersistencia.ImportarPedidos(s, ruta);
                Assert.AreEqual(1, r.Importados);
                Assert.AreEqual(1, r.Duplicados, "G2 es idéntico a G1");
                Assert.AreEqual(4, r.Omitidos, "peso excesivo, cliente inexistente, ya entregado y servicio inválido");
                Assert.AreEqual(5, r.Detalles.Cantidad, "un renglón de reporte por cada pedido que no entró");
                Assert.AreEqual(1, s.Catalogo.Cantidad);
                var (imp, omit) = ServicioPersistencia.Cargar(Demo(), ruta);
                Assert.AreEqual(1, imp); Assert.AreEqual(5, omit);
            }
            finally { Directory.Delete(Path.GetDirectoryName(ruta)!, true); }
        }

        [TestMethod]
        public void CP92_Json_ArchivosFaltantesOEscenarioSinAlmacen()
        {
            var s = Demo();
            Assert.ThrowsException<FileNotFoundException>(() => ServicioPersistencia.CargarEscenario("/no/existe.json"));
            Assert.ThrowsException<FileNotFoundException>(() => ServicioPersistencia.ImportarPedidos(s, "/no/existe.json"));
            string ruta = Temporal("sin_almacen.json");
            Directory.CreateDirectory(Path.GetDirectoryName(ruta)!);
            try
            {
                File.WriteAllText(ruta, "{\"Nodos\":[{\"Id\":\"D-1\",\"Nombre\":\"Casa\",\"Tipo\":\"Domicilio\",\"CodigoPostal\":\"80100\",\"X\":0,\"Y\":0}]}");
                Assert.ThrowsException<InvalidOperationException>(() => ServicioPersistencia.CargarEscenario(ruta));
                File.WriteAllText(ruta, "[]");
                Assert.ThrowsException<System.Text.Json.JsonException>(() => ServicioPersistencia.CargarEscenario(ruta), "un arreglo no es un escenario");
            }
            finally { Directory.Delete(Path.GetDirectoryName(ruta)!, true); }
        }

        // ============================== AUDITORÍA ==============================

        [TestMethod]
        public void CP93_Auditoria_DeshacerVariasYPilaVacia()
        {
            var s = Demo();
            Reg(s, "D-01"); Reg(s, "D-02", desc: "B"); Reg(s, "D-03", desc: "C");
            Assert.AreEqual(3, s.Auditoria.Cantidad);
            Assert.AreEqual(2, s.Deshacer(2));
            Assert.AreEqual(1, s.Auditoria.Cantidad);
            Assert.AreEqual(1, s.Deshacer(10), "pide más de las que hay: deshace solo las que existen");
            Assert.AreEqual(0, s.Deshacer(3), "con la pila vacía no hace nada");
            Assert.IsNull(s.Deshacer());
        }

        [TestMethod]
        public void CP94_Demo_PedidosAleatoriosRepartidosEntreAlmacenes()
        {
            var s = Demo();
            var creados = s.GenerarPedidosAleatorios(200, 11, repartirAlmacenes: true);
            Assert.AreEqual(200, creados.Cantidad);
            s.ProcesarRecepcion();
            int norte = s.DespachoDe("ALM-01").EnAlmacen, sur = s.DespachoDe("ALM-02").EnAlmacen;
            Assert.AreEqual(200, norte + sur);
            Assert.IsTrue(norte > 50 && sur > 50, $"reparto equilibrado: {norte} / {sur}");
            var sinRepartir = Demo(); sinRepartir.GenerarPedidosAleatorios(40, 3);
            sinRepartir.ProcesarRecepcion();
            Assert.AreEqual(0, sinRepartir.DespachoDe("ALM-02").EnAlmacen, "sin repartir todos salen del predeterminado");
        }
    }
}
