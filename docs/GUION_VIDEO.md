# Guion del video demostrativo (≈ 14 minutos)

**Requisitos de la guía:** enlace público en YouTube, **una sola toma continua**, pantalla nítida, **cámara web en la esquina inferior derecha** y los **dos integrantes** explicando teoría, gestión y código en ejecución.

**Preparación con OBS Studio:** escena con *Captura de pantalla* + *Dispositivo de captura de video* (la webcam) reducido y anclado abajo a la derecha. Graba a 1080p. Antes de grabar: aplicación compilada en **Release**, pestañas abiertas en el orden del guion, Visual Studio con el código a la mano y el Explorador de pruebas listo.

| Min | Quién | Qué mostrar | Qué decir (idea, no leer textual) |
|---|---|---|---|
| 0:00 – 0:45 | **Ambos** | Portada del reporte | Nombres, materias, empresa ficticia, problema: rastreo lento, despacho sin prioridad, rutas sin optimizar. |
| 0:45 – 2:30 | **Sebastián** | Reporte: viabilidad, costo/beneficio (gráfica de flujo), matriz de riesgos, Gantt | Viable en los 4 aspectos; inversión ≈ $23.9 k, recuperación en 3.3 meses, B/C 2.51. Riesgos críticos R01 y R04 y cómo se mitigaron. |
| 2:30 – 3:45 | **Nicolás** | Reporte: tabla de requerimientos, diagrama de casos de uso, especificación CU-05 | IEEE 830 con trazabilidad requerimiento → caso de prueba. Explicar un caso de uso completo con su flujo alterno. |
| 3:45 – 4:30 | **Sebastián** | Diagrama de arquitectura y de clases; Visual Studio: proyectos de la solución | Capas, dependencias en un solo sentido, interfaces (SOLID). Mostrar que no hay `List`/`Dictionary`: usings implícitos desactivados. |
| 4:30 – 6:30 | **Nicolás** | App: **Pedidos** (registrar un pedido express y generar 100) → **Almacén** (buffer → procesar → cola) | Buffer estático (cola circular, aritmética modular) contra dinámico (nodos); cómo se libera la memoria (desenlazar, GC). Montículo: padre (i−1)/2, flotar y hundir, O(log n), estable. Mostrar que los express salen primero. Abrir `ColaPrioridad.cs`. |
| 6:30 – 7:30 | **Nicolás** | App: **Asignar carga** → **Auditoría** → Deshacer 2 veces | Pila LIFO + patrón Comando: cada operación guarda cómo revertirse. Abrir `Pila.cs` (Desapilar pone `Siguiente = null`). |
| 7:30 – 8:45 | **Nicolás** | App: **Rastreo** de la misma guía con Hash, ABB y secuencial | FNV-1a, cubeta, encadenamiento, rehash con α > 0.75. ABB + AVL: por qué las guías consecutivas obligan a balancear (riesgo R04). Leer la traza en pantalla. |
| 8:45 – 10:45 | **Sebastián** | App: **Red y rutas**: ALM-01 → D-05, traza, ruta resaltada; luego D-15 (sin acceso); cerrar tramo ALM-01–D-06 y recalcular | Grafo con listas de adyacencia (por qué no matriz), Dijkstra con la cola propia y eliminación perezosa, relajación. Reconstrucción **recursiva** (caso base / caso recursivo). Grafo no conexo → ∞. Abrir `Dijkstra.cs`. |
| 10:45 – 11:30 | **Sebastián** | App: **Almacén** → Despachar vehículo → hoja de ruta → Confirmar entrega | Ruta de reparto con vecino más cercano; tiempo estimado; un pedido sin camino se queda en el vehículo. |
| 11:30 – 13:00 | **Sebastián** | App: **Banco de pruebas** (ordenamientos sin Inserción, para que sea rápido) y luego las gráficas del reporte | 10k/50k/100k; QuickSort 3 vías contra MergeSort y HeapSort; Inserción O(n²) ≈ 27 s; comparaciones contra n·log₂ n; urgencia casi O(n). Hash contra secuencial. |
| 13:00 – 13:40 | **Nicolás** | Visual Studio: Explorador de pruebas → Ejecutar todas → 62 en verde | Unitarias, integración y estrés; casos límite (pila vacía, buffer lleno, grafo no conexo); oráculos (Bellman-Ford). |
| 13:40 – 14:10 | **Ambos** | Repositorio en GitHub (historial de commits) | Commits de los dos; cierre con una conclusión de cada quien. |

## Lista de verificación antes de subir

- [ ] Se oye bien la voz de los dos y la cámara no tapa nada importante.
- [ ] El video está como **Público** (la guía pide enlace público); nunca **Privado**.
- [ ] El enlace está en el reporte (Anexo C) y en el README.
- [ ] Los dos aparecen en cámara y hablan de teoría **y** de código.
