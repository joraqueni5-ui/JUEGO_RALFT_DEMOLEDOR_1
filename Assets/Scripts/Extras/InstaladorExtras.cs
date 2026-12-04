using UnityEngine;
using UnityEngine.SceneManagement;
using DemoledorUnifranz.Game;
using DemoledorUnifranz.UI.Menus;

/// <summary>
/// Conecta los extras sin tener que editar las escenas: al cargar cada escena
///   - aplica el tema uniforme a los menús (TemaSerio),
///   - en cada piso cenital agrega GestorMiniVillanos, GestorPotenciadoresExtra e IntroNivel (escena de llegada),
///   - en los pisos y en el nivel final crea el ambiente visual (AmbienteNivel).
/// El sonido de ambiente lo pone GestorAudio según la escena.
/// </summary>
public static class InstaladorExtras
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Iniciar()
    {
        SceneManager.sceneLoaded -= AlCargarEscena;
        SceneManager.sceneLoaded += AlCargarEscena;
        AlCargarEscena(SceneManager.GetActiveScene(), LoadSceneMode.Single);   // la escena con la que arrancó el juego
    }

    private static void AlCargarEscena(Scene escena, LoadSceneMode modo)
    {
        TemaSerio.RestilizarEscena();
        Progreso.EmpezarNivel();

        PisoCenital piso = PisoCenital.Actual;
        if (piso != null && piso.gameObject.scene == escena && RedJuego.EsInvitadoEnPartida)
        {
            // Invitado del multijugador: el anfitrión simula; aquí solo el espejo, la decoración y el ambiente.
            MultijugadorNivel.PrepararInvitado(piso);
            if (Object.FindAnyObjectByType<DetallesEscenario>() == null) piso.gameObject.AddComponent<DetallesEscenario>();
        }
        else if (piso != null && piso.gameObject.scene == escena)
        {
            // Anfitrión del multijugador: segundo estudiante (remoto) y segundo demoledor.
            if (RedJuego.EsAnfitrionEnPartida) MultijugadorNivel.PrepararAnfitrion(piso);

            // Una cuadrilla de mini villanos por demoledor.
            bool primera = true;
            int cuadrillas = 0;
            foreach (DemoledorCenital d in Object.FindObjectsByType<DemoledorCenital>(FindObjectsInactive.Exclude))
            {
                // Unos segundos de calma (gente caminando) antes de que llegue el demoledor.
                d.esperaInicial = Mathf.Max(d.esperaInicial, 5.5f);
                // Con 4 jugadores hay 3 demoledores: solo 2 traen cuadrilla (así no se llena el mapa y el celular va a 60).
                if (cuadrillas >= 2) continue;
                cuadrillas++;
                GestorMiniVillanos gm = primera ? piso.GetComponent<GestorMiniVillanos>() : null;
                if (gm == null) gm = piso.gameObject.AddComponent<GestorMiniVillanos>();
                gm.demoledorAsignado = d;
                primera = false;
                // Unos segundos de calma (gente caminando) antes de que llegue el demoledor.
                d.esperaInicial = Mathf.Max(d.esperaInicial, 5.5f);
            }
            if (piso.GetComponent<GestorMiniVillanos>() == null) piso.gameObject.AddComponent<GestorMiniVillanos>();
            if (piso.GetComponent<GestorPotenciadoresExtra>() == null) piso.gameObject.AddComponent<GestorPotenciadoresExtra>();
            // En el tutorial no hay escena de llegada: el demoledor entra cuando lo indica la lección 4.
            if (!GameSession.Tutorial && piso.GetComponent<IntroNivel>() == null) piso.gameObject.AddComponent<IntroNivel>();
            foreach (JugadorCenital jug in Object.FindObjectsByType<JugadorCenital>(FindObjectsInactive.Exclude))
            {
                if (jug.GetComponent<ComentariosJugador>() == null) jug.gameObject.AddComponent<ComentariosJugador>();
                if (jug.GetComponent<IraEstudiante>() == null) jug.gameObject.AddComponent<IraEstudiante>();
            }
            if (Object.FindAnyObjectByType<DetallesEscenario>() == null) piso.gameObject.AddComponent<DetallesEscenario>();
            // Objetos sueltos que se empujan (sillas con ruedas, pelota, conos...): los simula quien simula el piso.
            if (piso.GetComponent<ObjetosEmpujablesPiso>() == null) piso.gameObject.AddComponent<ObjetosEmpujablesPiso>();
        }

        // En los dos equipos (cada uno lo arma igual): luces, cosas colgadas en las paredes y humo/chispas del daño.
        if (piso != null && piso.gameObject.scene == escena)
        {
            if (piso.GetComponent<IluminacionNivel>() == null) piso.gameObject.AddComponent<IluminacionNivel>();
            if (piso.GetComponent<DecoracionParedes>() == null) piso.gameObject.AddComponent<DecoracionParedes>();
            if (piso.GetComponent<DanoVisible>() == null) piso.gameObject.AddComponent<DanoVisible>();
            if (piso.GetComponent<AnimacionesAmbiente>() == null) piso.gameObject.AddComponent<AnimacionesAmbiente>();
            // Vida del escenario: vistas a La Paz, afiches de la U, objetos vivos, daño visible y reparar con gracia.
            if (piso.GetComponent<VidaEscenario>() == null) piso.gameObject.AddComponent<VidaEscenario>();
            // Modo supervivencia: oleadas de villanos (en los dos equipos: el anfitrión las maneja, el invitado ve el marcador).
            if (GameSession.Supervivencia && piso.GetComponent<ModoSupervivencia>() == null) piso.gameObject.AddComponent<ModoSupervivencia>();
            // El peligro propio del piso (charcos, cables, apagones, goteras o viento).
            if (piso.GetComponent<PeligrosPiso>() == null) piso.gameObject.AddComponent<PeligrosPiso>();
            // El accesorio elegido en PREMIOS, en tu personaje.
            foreach (JugadorCenital jug in Object.FindObjectsByType<JugadorCenital>(FindObjectsInactive.Exclude))
                if (!jug.controlRemoto) { AccesorioJugador.Poner(jug.gameObject); break; }
            // Temporada (Navidad / Halloween): adornos del piso y gorro en los estudiantes que no llevan accesorio.
            if (piso.GetComponent<DecoracionTemporada>() == null) piso.gameObject.AddComponent<DecoracionTemporada>();
            if (piso.GetComponent<PlantasVivas>() == null) piso.gameObject.AddComponent<PlantasVivas>();
            // TUTORIAL guiado (solo jugando solo, desde el botón TUTORIAL del menú).
            if (GameSession.Tutorial && !RedJuego.EnPartida && piso.GetComponent<TutorialGuiado>() == null) piso.gameObject.AddComponent<TutorialGuiado>();
            if (Temporada.Activa)
                foreach (JugadorCenital jug in Object.FindObjectsByType<JugadorCenital>(FindObjectsInactive.Exclude))
                    if (jug.controlRemoto || Progreso.AccesorioElegido <= 0) GorroTemporada.Poner(jug.gameObject, jug.Dibujo);
        }

        // Nivel final: nubes y pájaros en el cielo, el jefe final con sus 3 fases y el accesorio en el muñeco.
        if (escena.name == Escenas.NivelFinal && Object.FindAnyObjectByType<AmbienteFachada>() == null)
        {
            GameObject cielo = new GameObject("AmbienteFachada");
            SceneManager.MoveGameObjectToScene(cielo, escena);
            cielo.AddComponent<AmbienteFachada>();
        }
        if (escena.name == Escenas.NivelFinal && RedJuego.EsInvitadoEnPartida)
        {
            // Invitado del multijugador: el jefe, los peligros y los muñecos los simula el anfitrión (llegan por el espejo).
            if (Object.FindAnyObjectByType<MultijugadorNivel>() == null) MultijugadorNivel.PrepararInvitadoFachada(escena);
        }
        else if (escena.name == Escenas.NivelFinal && Object.FindAnyObjectByType<JefeFinal>() == null)
        {
            // Anfitrión del multijugador: un muñeco por cada invitado (antes de ponerle el accesorio al propio).
            if (RedJuego.EsAnfitrionEnPartida) MultijugadorNivel.PrepararAnfitrionFachada(escena);
            GameObject jefe = new GameObject("JefeFinal");
            SceneManager.MoveGameObjectToScene(jefe, escena);
            jefe.AddComponent<JefeFinal>();
            jefe.AddComponent<FuriaFachada>();     // la furia del estudiante también en la fachada
            jefe.AddComponent<IndicadorSubir>();   // si te caes: flecha "¡vuelve a subir!"
            jefe.AddComponent<PlataformasFachada>();   // sin tubos: andamios entre repisas y escalones en la planta baja
            jefe.AddComponent<IntroFinalJefe>();   // cinemática de entrada: la cámara sube, el demoledor ruge y la pantalla VS
            jefe.AddComponent<DetallesFachada>();   // macetas, palomas, gente que reacciona en las ventanas y la temporada
            Muneco m = Muneco.Local != null ? Muneco.Local : Object.FindAnyObjectByType<Muneco>();
            // El muñeco es el personaje elegido (antes era siempre el mismo y se confundía con el demoledor).
            if (m != null && !RedJuego.EnPartida) m.AplicarPersonaje(Personajes.Actual);
            if (m != null) AccesorioJugador.Poner(m.gameObject);
            if (m != null && Temporada.Activa && Progreso.AccesorioElegido <= 0)
                GorroTemporada.Poner(m.gameObject, m.Dibujo != null ? m.Dibujo : m.GetComponentInChildren<SpriteRenderer>());
        }

        bool esNivel = (piso != null && piso.gameObject.scene == escena) || escena.name == Escenas.NivelFinal;
        if (esNivel && Object.FindAnyObjectByType<AmbienteNivel>() == null)
        {
            GameObject g = new GameObject("[AmbienteNivel]");
            SceneManager.MoveGameObjectToScene(g, escena);
            g.AddComponent<AmbienteNivel>();
        }
    }
}
