# Plan de commits (historial equitativo)

La rúbrica de Fundamentos de Sistemas de Información (criterio 5, 10 pts) revisa que los **commits estén balanceados** entre los dos integrantes. Para que el historial sea real, **cada quien sube sus propios archivos desde su propia cuenta de GitHub**. Este plan reparte los archivos según los roles de la guía oficial.

## Preparación (una sola vez)

**Sebastián** crea el repositorio en GitHub, agrega a Nicolás como colaborador (*Settings > Collaborators*) y sube la base:

```bash
git init
git config user.name "Tu nombre"; git config user.email "tu-correo-de-github"
git add .gitignore README.md LogisticaRuteo.sln Directory.Build.props
git commit -m "Estructura inicial de la solución"
git branch -M main
git remote add origin https://github.com/<usuario>/LogisticaRuteo.git
git push -u origin main
```

**Nicolás** clona el repositorio y configura **su** nombre y correo de GitHub (`git config user.name` y `git config user.email`).

## Orden sugerido

> Algunos pasos intermedios no compilan solos porque usan clases que sube el compañero en el paso siguiente; es normal. La solución completa compila al terminar el paso 21.

| # | Quién | Archivos | Mensaje de commit |
|---|---|---|---|
| 1 | Sebastián | `src/Logistica.Estructuras/Logistica.Estructuras.csproj`, `Comun/`, `Excepciones/` | Fase 2: arreglo dinámico, nodos y excepciones |
| 2 | Nicolás | `Lineales/ListaEnlazada.cs`, `Lineales/BuffersRecepcion.cs` | Fase 2: lista enlazada y buffers estático/dinámico |
| 3 | Sebastián | `src/Logistica.Dominio/` (proyecto, `Modelos/RedYFlota.cs`, `Contratos/`) | Fase 2: TDA de red, flota e interfaces |
| 4 | Nicolás | `Modelos/Cliente.cs`, `Paquete.cs`, `Pedido.cs`, `GeneradorGuias.cs`, `Enumeraciones.cs` | Fase 2: TDA de clientes, paquetes y pedidos |
| 5 | Nicolás | `Lineales/ColaPrioridad.cs`, `Lineales/Pila.cs` | Fase 3: cola de prioridad (heap) y pila de auditoría |
| 6 | Nicolás | `Servicios/Modulos/ServicioDespacho.cs`, `ServicioAuditoria.cs` | Fase 3: despacho priorizado y auditoría |
| 7 | Sebastián | `Servicios/Logistica.Servicios.csproj`, `Modulos/ServicioAsignacionCarga.cs` | Fase 3: integración cola → asignación de carga |
| 8 | Nicolás | `NoLineales/FuncionesHash.cs`, `TablaHash.cs`, `ArbolBinarioBusqueda.cs` | Fase 4: tabla hash FNV-1a y ABB con AVL |
| 9 | Nicolás | `Modulos/ServicioCatalogo.cs` | Fase 4: catálogo con índices hash y ABB |
| 10 | Sebastián | `src/Logistica.Algoritmos/` (proyecto, `Busqueda/`) | Fase 4: búsquedas secuencial y binaria |
| 11 | Sebastián | `NoLineales/GrafoPonderado.cs`, `Algoritmos/Ruteo/Dijkstra.cs` | Fase 5: grafo ponderado y Dijkstra |
| 12 | Nicolás | `Algoritmos/Ruteo/ReconstruccionRuta.cs` | Fase 5: reconstrucción recursiva de la ruta |
| 13 | Sebastián | `Modulos/ServicioRuteo.cs`, `Datos/GeneradorDatos.cs` | Fase 5: servicio de ruteo y red de ejemplo |
| 14 | Nicolás | `Algoritmos/Ordenamiento/Ordenamientos.cs` | Fase 6: QuickSort 3 vías y comparativos |
| 15 | Sebastián | `Benchmark/BancoPruebas.cs`, `tools/Logistica.Benchmark/` | Fase 6: banco de pruebas 10k/50k/100k |
| 16 | Sebastián | `SistemaLogistico.cs`, `Persistencia/` | Fachada del sistema y respaldo JSON |
| 17 | Sebastián | `src/Logistica.UI/` (proyecto, `Program.cs`, `FrmPrincipal.cs`, `Controles/`) | Interfaz: ventana principal y controles |
| 18 | Nicolás | `Vistas/UcPedidos.cs`, `UcDespacho.cs`, `UcAuditoria.cs` | Interfaz: pedidos, despacho y auditoría |
| 19 | Sebastián | `Vistas/UcRutas.cs`, `UcOrdenamiento.cs`, `UcBenchmark.cs` | Interfaz: rutas, ordenamiento y benchmark |
| 20 | Nicolás | `tests/Logistica.Pruebas/` (proyecto y `Unitarias/`) | Fase 7: pruebas unitarias |
| 21 | Nicolás | `tests/Logistica.Pruebas/Integracion/` | Fase 7: pruebas de integración y estrés |
| 22 | Sebastián | `docs/` (diagramas, resultados) | Documentación: diagramas y resultados |
| 23 | Ambos | Reporte final PDF y ajustes del README | Entrega final |

En cada commit:

```bash
git pull                     # traer lo del compañero primero
git add <archivos del paso>
git commit -m "<mensaje>"
git push
```

> Antes de su commit, cada integrante debe leer y entender los archivos que sube: en el video ambos explican su parte frente al código.
