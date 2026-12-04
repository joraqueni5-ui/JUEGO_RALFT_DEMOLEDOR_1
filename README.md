<div align="center">

# 🔨 REPARALOFRANZ — Demoledor Unifranz

### ¡Que no se caiga la U!

Juego arcade 2D estilo *Ralph el demoledor* ambientado en la **Universidad Franz Tamayo**.
El demoledor **no se controla**: recorre cada piso rompiendo todo lo que encuentra.
Tú eres el estudiante que lo repara a martillazos antes de que el edificio se venga abajo.

![Unity](https://img.shields.io/badge/Unity-6000.5.7f1-000000?style=for-the-badge&logo=unity&logoColor=white)
![URP 2D](https://img.shields.io/badge/URP-2D-6f42c1?style=for-the-badge)
![C#](https://img.shields.io/badge/C%23-código-239120?style=for-the-badge&logo=csharp&logoColor=white)
![Plataformas](https://img.shields.io/badge/Windows%20%7C%20Android-v2.0-f5b800?style=for-the-badge)

<img src="https://raw.githubusercontent.com/crlale775/ejecutables-demoledor/main/capturas/menu.jpg" alt="Menú principal" width="860">

## ⬇️ [Descargar el juego (Windows y Android)](https://github.com/crlale775/ejecutables-demoledor)

El `.exe` (en `.zip`) y el `.apk`, con los requisitos del sistema y cómo instalarlos, están en
**[crlale775/ejecutables-demoledor](https://github.com/crlale775/ejecutables-demoledor)**.
Este repositorio tiene solo el proyecto de Unity.

</div>

---

## 🎮 El juego

<table>
  <tr>
    <td align="center"><img src="https://raw.githubusercontent.com/crlale775/ejecutables-demoledor/main/capturas/informatica.jpg" alt="Informática" width="420"><br><b>Laboratorios de Informática</b></td>
    <td align="center"><img src="https://raw.githubusercontent.com/crlale775/ejecutables-demoledor/main/capturas/gastronomia.jpg" alt="Gastronomía" width="420"><br><b>Gastronomía y Enfermería</b></td>
  </tr>
  <tr>
    <td align="center"><img src="https://raw.githubusercontent.com/crlale775/ejecutables-demoledor/main/capturas/tutorial.jpg" alt="Tutorial" width="420"><br><b>Tutorial:</b> campo de práctica con puertas que se abren</td>
    <td align="center"><img src="https://raw.githubusercontent.com/crlale775/ejecutables-demoledor/main/capturas/fachada.jpg" alt="Fachada" width="420"><br><b>Nivel final:</b> la fachada</td>
  </tr>
</table>

- **Campaña de 7 pisos** (planta baja y pisos 1 a 6) y un **nivel final** en la fachada del edificio, que se desbloquea al superar la terraza.
- **Tutorial** en un nivel aparte: el *campo de práctica*, con 4 estaciones (moverse, reparar, poderes y datos, y la arena del demoledor). Cada puerta se abre cuando cumples la lección, con flechas, aros y carteles en el escenario.
- **Supervivencia:** oleadas de villanos en *El Gran Hall*, con dificultad a elegir.
- **Multijugador de 2 a 4 jugadores** por Wi-Fi. Con 2 o 3 jugadores hay 2 demoledores; con 4 hay 3. Cada jugador tiene sus vidas: el que se queda sin vidas queda **desarmado** y un compañero lo revive con **4 martillazos**. Con más jugadores aparecen más poderes.
- **Furia de la carrera** (`K` + `L`): cada carrera tiene su aura y sus símbolos, y te vuelve imparable unos segundos.
- **Temporadas:** adornos, música y clima de **Halloween** y **Navidad** según la fecha.

### Reglas

- El demoledor recorre el piso con búsqueda **A\*** y rompe los objetos en tres estados: intacto → dañado → roto.
- Cada martillazo repara el objeto más cercano. Cada reparación y cada **bloqueo** (martillar algo justo antes de que lo golpee) le bajan energía.
- **Ganas** cuando el demoledor se queda sin energía, se rinde y llegas al **ascensor**.
- **Pierdes** si el destrozo pasa del límite del piso o si te quedas sin vidas.
- Cada piso da **hasta 3 estrellas**: vencer al demoledor, poco destrozo y leer todos los puntos **?**.
- **Poderes:** reparación total, vida extra, invencible, zapatillas turbo, martillo dorado, reloj de hielo y casco de obra.
- **Mini villanos** (aprendices, termitas robot, mini topadoras) y **peligros** por piso (charcos, cables, apagones, goteras y viento).

---

## 🕹️ Controles

### Pisos 0 a 6 (vista desde arriba)

| Acción | Tecla | Celular |
|---|---|---|
| Moverse | `W` `A` `S` `D` o flechas | Joystick |
| Martillar / reparar | `ENTER` | Botón del martillo |
| Furia | `K` + `L` | Botón del rayo |
| Ver el mapa completo | `TAB` (mantener) | Botón del mapa |
| Pausa | `ESC` | Botón de pausa |
| Reiniciar el piso | `R` | Desde la pausa |

### Nivel final (fachada)

| Acción | Tecla |
|---|---|
| Caminar | `A` / `D` |
| Trepar | `↑` |
| Bajar una repisa | `S` |
| Saltar / soltarse | `ESPACIO` |
| Martillar | `ENTER` |
| Furia | `K` + `L` |

En los menús: flechas o mouse para elegir, `ENTER`/`ESPACIO` para aceptar y `ESC` para volver.
Los controles táctiles aparecen solos en el celular.

---

## 🚀 Cómo abrir el proyecto

1. Instala **Git LFS** (`git lfs install`): la mayor parte del arte y el audio vive en LFS.
2. Clona el repositorio y ejecuta `git lfs pull`.
3. Abre la carpeta con **Unity 6000.5.7f1** desde Unity Hub y espera a que compile.
4. Abre **`Assets/Scenes/MenuPrincipal.unity`** y dale **Play**.
   También puedes abrir cualquier escena de `Assets/Scenes/Niveles/` para probar un piso suelto.

| Nivel | Escena |
|---|---|
| Planta baja | `Piso0_PlantaBaja.unity` |
| Piso 1 — Gastronomía y Enfermería | `Piso1_GastronomiaEnfermeria.unity` |
| Piso 2 — Informática | `Piso2_Informatica.unity` |
| Piso 3 — Aulas 300 | `Piso3_Aulas300.unity` |
| Piso 4 — Aulas 400 | `Piso4_Aulas400.unity` |
| Piso 5 — Aulas 500 | `Piso5_Aulas500.unity` |
| Piso 6 — Terraza y biblioteca | `Piso6_TerrazaBiblioteca.unity` |
| Nivel final | `NivelFinal_Fachada.unity` |

El tutorial (*campo de práctica*) y el escenario de supervivencia (*El Gran Hall*) se arman solos desde
`ConstructorTutorial` y `ConstructorSupervivencia` (menú **REPARALOFRANZ** del editor) y se juegan dentro de la escena de la planta baja.

### Compilar

El orden de escenas ya está en **File → Build Settings**: menú, pisos 0 a 6, nivel final y `FinJuego`.
Compila para **Windows** (x86_64) o **Android** (ARM64, Android 8.0 o superior).
Las compilaciones publicadas están en el [repositorio de descargas](https://github.com/crlale775/ejecutables-demoledor).

---

## 🧱 Cómo está armado

**Escenas**

- `MenuPrincipal` — inicio, menús, selector de personaje, multijugador y tutorial.
- `Assets/Scenes/Niveles/PisoN_*.unity` — un piso por escena; `NivelEscena` indica qué `DefinicionPiso` y qué mapa se juegan.
- `NivelFinal_Fachada` — la fachada con el jefe final, palomas, terremoto y escombros.
- `FinJuego` — resultado, medalla y récords.

**Datos**

- `Assets/Data/Pisos/Piso*.asset` — nombre, mapa de texto, leyenda, objetos, poderes, energía y estrellas de cada piso.
- `Assets/Prefabs/Mapas/Mapa_Piso*.prefab` — mapas armados desde el mapa de texto (`ConstructorPisoDesdeMapa`).
- `Assets/Resources/Tutorial` y `Assets/Resources/Supervivencia` — escenarios del tutorial y de supervivencia.
- `Assets/Resources/ArteNiveles.asset` y `BibliotecaSonidos.asset` — sprites y sonidos que se usan en ejecución.

**Scripts** (`Assets/Scripts`)

| Carpeta | Contenido |
|---|---|
| `Cenital/` | pisos vistos desde arriba: jugador, demoledor (A\*), mapa, paredes en relieve, objetos, ascensor y poderes |
| `EdificioAlto/` | fachada: secciones, repisas, jefe final, furia, peligros y detalles |
| `Extras/` | tutorial, supervivencia, mini villanos, peligros, furia, temporadas, personajes y ambiente |
| `Red/` | multijugador por Wi-Fi: sala de 2 a 4 jugadores, espejo del anfitrión y entrada de los invitados |
| `Menus/` | menús, pantallas, pausa, transiciones y récords |
| `Game/` | `GameSession`, nombres de escenas y flujo entre pisos |
| `Audio/`, `Arte/`, `Camara/`, `UI/` | sonido, sprites, cámaras y controles táctiles |
| `Editor/` | constructores de mapas, del tutorial, de supervivencia, del atlas y de los builds |

**Multijugador**

Conexión TCP (puerto `47811`) y búsqueda de partidas por UDP (puerto `47812`), sin paquetes externos.
El anfitrión simula la partida y manda a los invitados el estado de la escena; cada invitado manda su movimiento,
sus martillazos y su furia.

---

## ⚙️ Ajustes rápidos desde el Inspector

- `DefinicionPiso`: energía inicial, energía por reparación y por bloqueo, límite de destrozo, ritmo del demoledor, poderes y estrellas.
- `PisoCenital`: mapa de la escena, marcas de estado para depurar y cámara.
- `JugadorCenital`: velocidad, radio y momento de reparación, poderes y teclas.
- `Muneco`: velocidad, salto, trepado, radio de martillo y teclas.
- `GestorJuego`: vidas, puntos por reparación, límite de derrumbe y pausa.

---

<div align="center">

### 👥 Equipo

**Shaden Cruz** · **Jhonatan** · **Alejandro Cesar** · **Jorge Armando**

Universidad Franz Tamayo — 2026

</div>
