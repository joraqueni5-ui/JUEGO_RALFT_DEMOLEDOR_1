using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using DemoledorUnifranz.Game;
using DemoledorUnifranz.UI.Menus;

/// <summary>
/// El nivel en modo multijugador (2 a 4 jugadores).
/// ANFITRIÓN: crea un estudiante por cada invitado (lo maneja ese invitado por la red) y los DEMOLEDORES extra
/// (2 jugadores → 2, 3 → 2, 4 → 3), espera a que todos carguen y les manda el mundo (EspejoAnfitrion) y el estado del HUD
/// (cada uno recibe sus propias vidas, poderes y furia).
/// INVITADO: apaga la simulación local (el anfitrión manda), dibuja el espejo, sigue con la cámara a su personaje,
/// muestra su barra de furia y manda su movimiento, sus martillazos, sus saltos y su K + L.
/// En el nivel final (la fachada) es igual: un muñeco por jugador y un solo jefe.
/// </summary>
public class MultijugadorNivel : MonoBehaviour
{
    private static MultijugadorNivel actual;

    // Estado que llega del anfitrión (lo leen AmbienteNivel y otros en el invitado).
    public static bool FuriaRed, RabiaRed, FrioRed;

    private bool anfitrion, fachada;
    private float limiteEspera;
    private bool esperandoInvitado;
    private Canvas aviso;

    /// <summary>Anfitrión: invitados que ya cargaron la escena (bit i = el jugador i está listo).</summary>
    private static int listosMascara;

    // Invitado
    private Transform marcador;
    private IraEstudiante iraEspejo;
    private GestorJuego gestor;
    private float proximoEnvio, proximaLimpieza;
    private int martillazos, saltos, arribasPulsados, abajosPulsados;
    private bool pedirIra, abajoTactilAntes;
    private bool tieneMarcador;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Iniciar()
    {
        RedJuego.AlMensaje -= AlMensajeGlobal;
        RedJuego.AlMensaje += AlMensajeGlobal;
    }

    private static void AlMensajeGlobal(byte tipo, BinaryReader r)
    {
        switch (tipo)
        {
            case MsgRed.Cargar:
                if (RedJuego.EsInvitado) CargarComoInvitado(r);
                break;

            case MsgRed.ListoEscena:
                if (RedJuego.EsAnfitrion)
                {
                    listosMascara |= 1 << Mathf.Clamp(RedJuego.Remitente, 0, RedJuego.MaxJugadores - 1);
                    RevisarListos();
                }
                break;

            case MsgRed.Entrada:
                if (RedJuego.EsAnfitrion) AplicarEntrada(r, RedJuego.Remitente);
                break;

            case MsgRed.PedirSprite:
                // Se le manda el PNG solo a quien lo pidió.
                if (RedJuego.EsAnfitrion && EspejoAnfitrion.Actual != null) EspejoAnfitrion.Actual.EnviarPng(r.ReadInt32(), RedJuego.Remitente);
                break;

            case MsgRed.Mundo:
            case MsgRed.SpriteDef:
            case MsgRed.SpritePng:
                if (RedJuego.EsInvitado && EspejoInvitado.Actual != null) EspejoInvitado.Actual.Procesar(tipo, r);
                break;

            case MsgRed.Evento:
                if (RedJuego.EsInvitado) AplicarEvento(r);
                break;
        }
    }

    /// <summary>Anfitrión: el espejo empieza recién cuando TODOS los invitados presentes cargaron (así nadie se pierde el estado inicial).</summary>
    private static void RevisarListos()
    {
        if (EspejoAnfitrion.Actual == null) return;
        bool todos = true;
        for (int i = 1; i < RedJuego.MaxJugadores; i++)
            if (RedJuego.Presente(i) && (listosMascara & (1 << i)) == 0) todos = false;
        if (todos) EspejoAnfitrion.Actual.invitadoListo = true;
    }

    // ------------------------------------------------------------ carga de escenas (invitado)
    private static void CargarComoInvitado(BinaryReader r)
    {
        string escena = r.ReadString();
        GameSession.PisoActual = r.ReadInt32();
        GameSession.PuntosAcumulados = r.ReadInt32();
        GameSession.VidasAlEmpezarPiso = r.ReadInt32();
        GameSession.Puntaje = r.ReadInt32();
        GameSession.Victoria = r.ReadBoolean();
        GameSession.HayDatosDerrumbe = r.ReadBoolean();
        GameSession.Reparaciones = r.ReadInt32();
        GameSession.PorcentajeDestruido = r.ReadSingle();
        Dificultad.Actual = (Dificultad.Nivel)Mathf.Clamp(r.ReadByte(), 0, 2);
        GameSession.Supervivencia = r.ReadBoolean();
        Temporada.FijarRemoto((TemaTemporada)Mathf.Clamp(r.ReadByte(), 0, 2));
        RedJuego.JugadoresEsperados = Mathf.Clamp(r.ReadByte(), 2, RedJuego.MaxJugadores);
        RedJuego.MascaraPresentes = r.ReadByte() | 1;
        for (int i = 0; i < RedJuego.MaxJugadores; i++) RedJuego.PersonajesRed[i] = r.ReadInt32();
        for (int i = 0; i < RedJuego.MaxJugadores; i++) RedJuego.NombresJugadores[i] = r.ReadString();
        GameSession.ModoSeleccionado = GameSession.ModoElegido.Pisos;
        int propio = RedJuego.PersonajesRed[Mathf.Clamp(RedJuego.MiIndice, 0, RedJuego.MaxJugadores - 1)];
        if (propio >= 0 && propio < Personajes.Elegibles.Length) Personajes.Indice = propio;
        RedJuego.MarcarPartidaIniciada();
        if (LobbyRed.Abierto) { LobbyRed l = Object.FindAnyObjectByType<LobbyRed>(); if (l != null) Object.Destroy(l.gameObject); }
        if (!NavegadorEscenas.Cargar(escena)) SceneManager.LoadScene(escena);
    }

    /// <summary>Se cortó la conexión con todos en medio de la partida (o el invitado perdió al anfitrión).</summary>
    public static void ConexionPerdida()
    {
        string motivo = string.IsNullOrEmpty(RedJuego.UltimoMensaje) ? "Se perdió la conexión." : RedJuego.UltimoMensaje;
        if (actual != null && actual.anfitrion)
        {
            // El anfitrión sigue jugando solo (contra los demoledores que ya estaban).
            for (int i = 1; i < RedJuego.MaxJugadores; i++) QuitarJugador(i);
            Time.timeScale = 1f;
            GestorJuego g = Object.FindAnyObjectByType<GestorJuego>();
            if (g != null) g.Aviso("TUS COMPAÑEROS SE DESCONECTARON: ¡SIGUES SOLO!", 3.5f);
            actual.esperandoInvitado = false;
            if (actual.aviso != null) Destroy(actual.aviso.gameObject);
            return;
        }
        if (actual != null || SceneManager.GetActiveScene().name != Escenas.MenuPrincipal)
        {
            Time.timeScale = 1f;
            AvisoRed.Mostrar(motivo, 3f);
            if (!NavegadorEscenas.Cargar(Escenas.MenuPrincipal)) SceneManager.LoadScene(Escenas.MenuPrincipal);
        }
    }

    /// <summary>Anfitrión: un invitado se fue en medio de la partida; los demás siguen.</summary>
    public static void JugadorDesconectado(int indice, string nombre)
    {
        if (actual == null || !actual.anfitrion) return;
        QuitarJugador(indice);
        RevisarListos();
        GestorJuego g = Object.FindAnyObjectByType<GestorJuego>();
        if (g != null) g.Aviso((string.IsNullOrEmpty(nombre) ? "UN COMPAÑERO" : nombre.ToUpperInvariant()) + " SE DESCONECTÓ", 3f);
    }

    private static void QuitarJugador(int indice)
    {
        JugadorCenital j = JugadorCenital.PorIndice(indice);
        if (j != null && j.controlRemoto) Object.Destroy(j.gameObject);
        Muneco m = Muneco.PorIndice(indice);
        if (m != null && m.controlRemoto) Object.Destroy(m.gameObject);
        GestorJuego g = Object.FindAnyObjectByType<GestorJuego>();
        if (g != null) g.QuitarJugadorRed(indice);
    }

    // ------------------------------------------------------------ preparar el piso
    /// <summary>
    /// Anfitrión: un estudiante por invitado (remoto) y los demoledores extra. Se llama al cargar el piso, antes de los Start.
    /// </summary>
    public static void PrepararAnfitrion(PisoCenital piso)
    {
        actual = CrearControlador(piso.gameObject.scene, true, false);

        JugadorCenital j0 = Object.FindAnyObjectByType<JugadorCenital>();
        if (j0 != null)
        {
            j0.indiceRed = 0;
            j0.controlRemoto = false;
            j0.personaje = FichaDe(RedJuego.PersonajesRed[0]);
            for (int i = 1; i < RedJuego.MaxJugadores; i++)
            {
                if (!RedJuego.Presente(i)) continue;
                GameObject copia = Object.Instantiate(j0.gameObject, j0.transform.position + Vector3.right * i, j0.transform.rotation, j0.transform.parent);
                copia.name = "Jugador" + (i + 1) + " (invitado)";
                JugadorCenital ji = copia.GetComponent<JugadorCenital>();
                ji.indiceRed = i;
                ji.controlRemoto = true;
                ji.personaje = FichaDe(RedJuego.PersonajesRed[i]);
                // Sin restos del original (componentes que agregan los extras se agregan después a cada uno).
                foreach (IraEstudiante ie in copia.GetComponents<IraEstudiante>()) Object.DestroyImmediate(ie);
                foreach (ComentariosJugador c in copia.GetComponents<ComentariosJugador>()) Object.DestroyImmediate(c);
            }
        }

        // Demoledores: 2 jugadores → 2, 3 → 2, 4 → 3 (más sería demasiado para estos mapas y para el celular).
        DemoledorCenital d0 = Object.FindAnyObjectByType<DemoledorCenital>();
        if (d0 != null && !GameSession.Supervivencia)
        {
            d0.numero = 0;
            int total = RedJuego.DemoledoresPara(RedJuego.JugadoresPresentes);
            for (int k = 1; k < total; k++)
            {
                float lado = k % 2 == 1 ? 1.6f : -1.6f;
                GameObject copia = Object.Instantiate(d0.gameObject, d0.transform.position + new Vector3(lado, 0f, 0f), d0.transform.rotation, d0.transform.parent);
                copia.name = "Demoledor" + (k + 1);
                DemoledorCenital dk = copia.GetComponent<DemoledorCenital>();
                dk.numero = k;
                dk.desplazamientoEntrada = new Vector2(lado, 0f);
                dk.retrasoEntrada = 3f * k;
            }
        }
        else if (d0 != null)
        {
            // Supervivencia: ModoSupervivencia arma las oleadas; aquí solo un segundo villano como antes.
            d0.numero = 0;
            GameObject copia = Object.Instantiate(d0.gameObject, d0.transform.position + new Vector3(1.6f, 0f, 0f), d0.transform.rotation, d0.transform.parent);
            copia.name = "Demoledor2";
            DemoledorCenital d1 = copia.GetComponent<DemoledorCenital>();
            d1.numero = 1;
            d1.desplazamientoEntrada = new Vector2(1.6f, 0f);
            d1.retrasoEntrada = 3f;
        }
    }

    /// <summary>Anfitrión, nivel final: un muñeco por invitado (lo maneja él por la red). El jefe sigue siendo uno.</summary>
    public static void PrepararAnfitrionFachada(Scene escena)
    {
        actual = CrearControlador(escena, true, true);
        Muneco m0 = Muneco.Local != null ? Muneco.Local : Object.FindAnyObjectByType<Muneco>();
        if (m0 == null) return;
        m0.indiceRed = 0;
        m0.controlRemoto = false;
        for (int i = 1; i < RedJuego.MaxJugadores; i++)
        {
            if (!RedJuego.Presente(i)) continue;
            GameObject copia = Object.Instantiate(m0.gameObject, m0.transform.position + Vector3.right * (0.7f * i), m0.transform.rotation, m0.transform.parent);
            copia.name = "Muneco" + (i + 1) + " (invitado)";
            Muneco mi = copia.GetComponent<Muneco>();
            mi.indiceRed = i;
            mi.controlRemoto = true;
            mi.AplicarPersonaje(FichaDe(RedJuego.PersonajesRed[i]));   // cada uno con su personaje
        }
        m0.AplicarPersonaje(FichaDe(RedJuego.PersonajesRed[0]));
    }

    private static MultijugadorNivel CrearControlador(Scene escena, bool esAnfitrion, bool esFachada)
    {
        GameObject g = new GameObject("[Multijugador]");
        SceneManager.MoveGameObjectToScene(g, escena);
        MultijugadorNivel m = g.AddComponent<MultijugadorNivel>();
        m.anfitrion = esAnfitrion;
        m.fachada = esFachada;
        if (esAnfitrion)
        {
            listosMascara = 0;
            g.AddComponent<EspejoAnfitrion>();
        }
        return m;
    }

    private static Personajes.Ficha FichaDe(int indice)
    {
        Personajes.Ficha[] e = Personajes.Elegibles;
        if (indice >= 0 && indice < e.Length) return e[indice];
        return Personajes.Actual;
    }

    /// <summary>Invitado: apaga lo que simula el anfitrión y prepara el espejo. Se llama al cargar el piso.</summary>
    public static void PrepararInvitado(PisoCenital piso)
    {
        actual = CrearControlador(piso.gameObject.scene, false, false);

        GameObject espejo = new GameObject("[EspejoRed]");
        SceneManager.MoveGameObjectToScene(espejo, piso.gameObject.scene);
        espejo.AddComponent<EspejoInvitado>();

        foreach (JugadorCenital j in Object.FindObjectsByType<JugadorCenital>(FindObjectsInactive.Exclude)) j.gameObject.SetActive(false);
        foreach (DemoledorCenital d in Object.FindObjectsByType<DemoledorCenital>(FindObjectsInactive.Exclude)) d.gameObject.SetActive(false);
        foreach (EstudianteNPC n in Object.FindObjectsByType<EstudianteNPC>(FindObjectsInactive.Exclude)) n.gameObject.SetActive(false);

        actual.marcador = new GameObject("MarcadorInvitado").transform;
        actual.marcador.SetParent(actual.transform, false);
        actual.marcador.position = piso.Mapa != null && piso.Mapa.spawnJugador != null ? piso.Mapa.spawnJugador.position : Vector3.zero;
        CamaraPisoCenital.ObjetivoExterno = actual.marcador;

        // Barra de furia propia (la furia la calcula el anfitrión).
        GameObject ira = new GameObject("FuriaInvitado");
        SceneManager.MoveGameObjectToScene(ira, piso.gameObject.scene);
        actual.iraEspejo = ira.AddComponent<IraEstudiante>();
        actual.iraEspejo.espejo = true;
        actual.iraEspejo.fichaEspejo = FichaDe(RedJuego.PersonajesRed[Mathf.Clamp(RedJuego.MiIndice, 0, RedJuego.MaxJugadores - 1)]);

        RedJuego.Enviar(MsgRed.ListoEscena, w => w.Write(piso.gameObject.scene.name));
    }

    /// <summary>
    /// Invitado, nivel final: apaga el muñeco local, el jefe y los peligros (todo eso lo simula el anfitrión y llega por el
    /// espejo), y la cámara sigue a SU muñeco.
    /// </summary>
    public static void PrepararInvitadoFachada(Scene escena)
    {
        actual = CrearControlador(escena, false, true);

        GameObject espejo = new GameObject("[EspejoRed]");
        SceneManager.MoveGameObjectToScene(espejo, escena);
        espejo.AddComponent<EspejoInvitado>();

        foreach (Muneco m in Object.FindObjectsByType<Muneco>(FindObjectsInactive.Include))
        {
            m.enabled = false;
            Rigidbody2D rb = m.GetComponent<Rigidbody2D>();
            if (rb != null) rb.simulated = false;
        }
        foreach (DemoledorAutomatico d in Object.FindObjectsByType<DemoledorAutomatico>(FindObjectsInactive.Include)) d.enabled = false;
        foreach (PeligrosFachada p in Object.FindObjectsByType<PeligrosFachada>(FindObjectsInactive.Include)) p.enabled = false;
        foreach (TerremotoFachada t in Object.FindObjectsByType<TerremotoFachada>(FindObjectsInactive.Include)) t.enabled = false;
        foreach (EnergiaDemoledorFachada e in Object.FindObjectsByType<EnergiaDemoledorFachada>(FindObjectsInactive.Include)) e.enabled = false;

        actual.marcador = new GameObject("MarcadorInvitado").transform;
        actual.marcador.SetParent(actual.transform, false);
        Muneco local = Object.FindAnyObjectByType<Muneco>(FindObjectsInactive.Include);
        actual.marcador.position = local != null ? local.transform.position : Vector3.zero;
        foreach (CamaraSeguimiento c in Object.FindObjectsByType<CamaraSeguimiento>(FindObjectsInactive.Include))
        {
            c.objetivo = actual.marcador;
            c.demoledor = null;   // el demoledor local está apagado (el de verdad llega por el espejo)
        }

        RedJuego.Enviar(MsgRed.ListoEscena, w => w.Write(escena.name));
    }

    private void Start()
    {
        gestor = FindAnyObjectByType<GestorJuego>();
        if (anfitrion)
        {
            StartCoroutine(ColocarCompaneros());
            StartCoroutine(Etiquetas());
            RevisarListos();
            if (!(EspejoAnfitrion.Actual != null && EspejoAnfitrion.Actual.invitadoListo)) StartCoroutine(EsperarInvitados());
        }
        else OcultarLocales();
    }

    private void OnDestroy()
    {
        if (actual == this) actual = null;
        if (!anfitrion && CamaraPisoCenital.ObjetivoExterno == marcador) CamaraPisoCenital.ObjetivoExterno = null;
        FuriaRed = RabiaRed = FrioRed = false;
        GestorAudio.Tension("red", false);
    }

    /// <summary>Los compañeros empiezan en baldosas libres junto a la salida del primero (en la fachada, al lado en la vereda).</summary>
    private IEnumerator ColocarCompaneros()
    {
        yield return null;
        if (fachada) yield break;
        PisoCenital piso = PisoCenital.Actual;
        JugadorCenital j0 = JugadorCenital.PorIndice(0);
        if (piso == null || piso.Mapa == null || j0 == null) yield break;
        Vector2 base0 = j0.transform.position;
        List<Vector2> usados = new List<Vector2> { base0 };
        for (int i = 1; i < RedJuego.MaxJugadores; i++)
        {
            JugadorCenital ji = JugadorCenital.PorIndice(i);
            if (ji == null) continue;
            Vector2 mejor = base0 + Vector2.right * i;
            float md = float.MaxValue;
            foreach (Vector2 c in piso.Mapa.CentrosTransitables)
            {
                float d = Vector2.Distance(c, base0);
                if (d < 0.8f || d > 3.5f) continue;
                bool ocupado = false;
                foreach (Vector2 u in usados) if (Vector2.Distance(u, c) < 0.8f) ocupado = true;
                if (ocupado) continue;
                float puntaje = Mathf.Abs(d - 1.2f * i) + Mathf.Abs(c.y - base0.y) * 0.3f;
                if (puntaje < md) { md = puntaje; mejor = c; }
            }
            usados.Add(mejor);
            ji.Reaparecer(new Vector3(mejor.x, mejor.y, j0.transform.position.z));
        }
    }

    /// <summary>Etiqueta "J1", "J2"... del color de cada jugador encima de su personaje (la ven todos por el espejo).</summary>
    private IEnumerator Etiquetas()
    {
        yield return null;
        yield return null;
        for (int i = 0; i < RedJuego.MaxJugadores; i++)
        {
            Transform t = null;
            float alto = 1.75f;
            JugadorCenital j = JugadorCenital.PorIndice(i);
            if (j != null && !fachada) t = j.transform;
            Muneco m = fachada ? Muneco.PorIndice(i) : null;
            if (m != null) { t = m.transform; alto = 1.25f; }
            if (t == null || t.Find("EtiquetaJugador") != null) continue;
            int p = RedJuego.PersonajesRed[i];
            string nombre = p >= 0 && p < Personajes.Elegibles.Length ? Personajes.Elegibles[p].nombre.ToUpperInvariant() : "";
            TextMesh tm = Provisional.CrearTexto(t, "EtiquetaJugador", "J" + (i + 1) + (fachada && nombre.Length > 0 ? " " + nombre : ""),
                fachada ? 0.22f : 0.26f, LobbyRed.ColorJugador(i), 300);
            tm.transform.localPosition = new Vector3(0f, alto, 0f);
        }
    }

    /// <summary>El anfitrión espera (con el tiempo detenido) a que todos los invitados terminen de cargar.</summary>
    private IEnumerator EsperarInvitados()
    {
        yield return null;
        esperandoInvitado = true;
        limiteEspera = Time.unscaledTime + 25f;
        aviso = AvisoRed.CrearCartel(RedJuego.JugadoresPresentes > 2 ? "ESPERANDO A QUE TUS COMPAÑEROS CARGUEN..." : "ESPERANDO A QUE TU COMPAÑERO CARGUE...");
        while (esperandoInvitado && RedJuego.EsAnfitrionEnPartida && Time.unscaledTime < limiteEspera &&
               !(EspejoAnfitrion.Actual != null && EspejoAnfitrion.Actual.invitadoListo))
        {
            Time.timeScale = 0f;
            yield return null;
        }
        esperandoInvitado = false;
        if (aviso != null) Destroy(aviso.gameObject);
        // Si alguien no cargó a tiempo, igual se empieza (con los que estén).
        if (EspejoAnfitrion.Actual != null) EspejoAnfitrion.Actual.invitadoListo = true;
        if (gestor == null || !gestor.EstaEnPausa) Time.timeScale = 1f;
    }

    // ------------------------------------------------------------ HUD (anfitrión escribe, invitados leen)
    private static GestorJuego gestorHud;

    public static void EscribirHud(BinaryWriter w)
    {
        if (gestorHud == null) gestorHud = Object.FindAnyObjectByType<GestorJuego>();
        GestorJuego g = gestorHud;
        w.Write(g != null ? g.Puntos : 0);
        w.Write(g != null ? g.MensajeVisible ?? "" : "");

        PisoCenital p = PisoCenital.Actual;
        float energia = 100f;
        if (p != null) energia = p.EnergiaPorcentaje;
        else
        {
            EnergiaDemoledorFachada ef = Object.FindAnyObjectByType<EnergiaDemoledorFachada>();
            if (ef != null) energia = ef.Porcentaje;
        }
        w.Write(energia);
        bool furia = false, rabia = false, frio = false;
        foreach (DemoledorCenital d in DemoledorCenital.Todos)
        {
            if (d == null || !d.isActiveAndEnabled || !d.EnPiso) continue;
            furia |= d.EnFuria; rabia |= d.EnRabia; frio |= d.Congelado;
        }
        int flags = 0;
        if (p != null && p.Rendido) flags |= 1;
        if (p != null && p.DemoledorSalio) flags |= 2;
        if (p != null && p.Terminado) flags |= 4;
        if (p != null && p.Mapa != null && p.Mapa.ventanal != null && p.Mapa.ventanal.Roto) flags |= 8;
        if (furia) flags |= 16;
        if (rabia) flags |= 32;
        if (frio) flags |= 64;
        if (GestorAudio.HayTension) flags |= 128;
        w.Write((byte)flags);
        w.Write(GestorAudio.AmenazaActual);

        List<ObjetoReparable> objetos = p != null && p.Mapa != null ? p.Mapa.objetos : null;
        int n = objetos != null ? objetos.Count : 0;
        w.Write((ushort)n);
        for (int i = 0; i < n; i++)
        {
            ObjetoReparable o = objetos[i];
            byte b = o != null ? (byte)((int)o.Estado | (o.Amenazado ? 4 : 0)) : (byte)0;
            w.Write(b);
        }
        List<int> leidas = new List<int>();
        if (p != null) leidas.AddRange(p.InfoLeidas);
        w.Write((byte)Mathf.Min(255, leidas.Count));
        for (int i = 0; i < leidas.Count && i < 255; i++) w.Write((byte)Mathf.Clamp(leidas[i], 0, 255));

        // Lo de cada invitado: sus vidas, sus poderes, dónde está y su furia.
        int cuantos = 0;
        for (int i = 1; i < RedJuego.MaxJugadores; i++) if (RedJuego.Presente(i)) cuantos++;
        w.Write((byte)cuantos);
        for (int i = 1; i < RedJuego.MaxJugadores; i++)
        {
            if (!RedJuego.Presente(i)) continue;
            w.Write((byte)i);
            w.Write((byte)Mathf.Clamp(g != null ? g.VidasDe(i) : 0, 0, 255));
            JugadorCenital inv = JugadorCenital.PorIndice(i);
            Muneco mun = inv == null ? Muneco.PorIndice(i) : null;
            w.Write(inv != null ? inv.TextoPoderes() ?? "" : mun != null && mun.Desarmado ? Muneco.TextoDesarmado : "");
            Transform t = inv != null ? inv.transform : mun != null ? mun.transform : null;
            w.Write(t != null);
            if (t != null) { w.Write(t.position.x); w.Write(t.position.y); }
            IraEstudiante ira = inv != null ? inv.ira : null;
            w.Write(ira != null ? ira.Carga : 0f);
            w.Write(ira != null && ira.EstaActiva);
            w.Write(ira != null && ira.Transformando);
        }
    }

    private static readonly List<int> leidasTmp = new List<int>();

    public static void LeerHud(BinaryReader r)
    {
        int puntos = r.ReadInt32();
        string mensaje = r.ReadString();
        float energia = r.ReadSingle();
        int flags = r.ReadByte();
        float amenaza = r.ReadSingle();
        int n = r.ReadUInt16();
        PisoCenital p = PisoCenital.Actual;
        List<ObjetoReparable> objetos = p != null && p.Mapa != null ? p.Mapa.objetos : null;
        for (int i = 0; i < n; i++)
        {
            byte b = r.ReadByte();
            if (objetos == null || i >= objetos.Count || objetos[i] == null) continue;
            objetos[i].FijarEstadoRed((EstadoObjeto)(b & 3), (b & 4) != 0);
        }
        int nl = r.ReadByte();
        leidasTmp.Clear();
        for (int i = 0; i < nl; i++) leidasTmp.Add(r.ReadByte());

        int vidas = 0;
        string poderes = "";
        bool hayPos = false;
        Vector2 pos = Vector2.zero;
        float carga = 0f;
        bool iraActiva = false, iraTransformando = false;
        int cuantos = r.ReadByte();
        for (int k = 0; k < cuantos; k++)
        {
            int i = r.ReadByte();
            int v = r.ReadByte();
            string pod = r.ReadString();
            bool hp = r.ReadBoolean();
            Vector2 ps = Vector2.zero;
            if (hp) ps = new Vector2(r.ReadSingle(), r.ReadSingle());
            float c = r.ReadSingle();
            bool ia = r.ReadBoolean(), it = r.ReadBoolean();
            if (i != RedJuego.MiIndice) continue;
            vidas = v; poderes = pod; hayPos = hp; pos = ps; carga = c; iraActiva = ia; iraTransformando = it;
        }

        FuriaRed = (flags & 16) != 0;
        RabiaRed = (flags & 32) != 0;
        FrioRed = (flags & 64) != 0;
        GestorAudio.Tension("red", (flags & 128) != 0);
        if (amenaza > 0f) GestorAudio.Amenaza(amenaza);

        if (p != null) p.FijarEstadoRed(energia, (flags & 1) != 0, (flags & 2) != 0, (flags & 4) != 0, (flags & 8) != 0, leidasTmp);
        else
        {
            EnergiaDemoledorFachada ef = Object.FindAnyObjectByType<EnergiaDemoledorFachada>(FindObjectsInactive.Include);
            if (ef != null) ef.FijarRemoto(energia);
        }

        if (actual == null) return;
        if (actual.gestor == null) actual.gestor = Object.FindAnyObjectByType<GestorJuego>();
        if (actual.gestor != null) actual.gestor.FijarEspejo(puntos, vidas, mensaje, poderes);
        if (actual.iraEspejo != null) actual.iraEspejo.FijarEspejo(carga, iraActiva, iraTransformando);
        if (hayPos && actual.marcador != null)
        {
            actual.objetivoMarcador = new Vector3(pos.x, pos.y, 0f);
            if (!actual.tieneMarcador) { actual.marcador.position = actual.objetivoMarcador; actual.tieneMarcador = true; }
        }
    }

    private Vector3 objetivoMarcador;

    // ------------------------------------------------------------ eventos (invitado)
    private static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();

    private static void AplicarEvento(BinaryReader r)
    {
        byte ev = r.ReadByte();
        switch (ev)
        {
            case EvRed.Sonido:
            {
                string nombre = r.ReadString();
                float vol = r.ReadSingle(), tono = r.ReadSingle();
                GestorAudio.Reproducir(nombre, vol, tono);
                break;
            }
            case EvRed.Clip:
            {
                string clave = r.ReadString(), nombre = r.ReadString();
                float vol = r.ReadSingle();
                AudioClip c;
                if (!clips.TryGetValue(nombre, out c))
                {
                    c = null;
                    foreach (AudioClip x in Resources.FindObjectsOfTypeAll<AudioClip>()) if (x != null && x.name == nombre) { c = x; break; }
                    clips[nombre] = c;
                }
                if (c != null) GestorAudio.ReproducirClip(clave, c, vol);
                break;
            }
            case EvRed.Bucle:
            {
                string clave = r.ReadString(), nombre = r.ReadString();
                bool activo = r.ReadBoolean();
                float vol = r.ReadSingle();
                GestorAudio.Bucle("red_" + clave, nombre, activo, vol);
                break;
            }
            case EvRed.Temblor:
                CamaraPisoCenital.Temblar(r.ReadSingle(), r.ReadSingle());
                break;
            case EvRed.AvisoUlti:
            {
                string m = r.ReadString();
                float s = r.ReadSingle();
                bool bordes = r.ReadBoolean();
                Color c = new Color(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                AvisoUlti.Mostrar(m, s, bordes, c);
                break;
            }
            case EvRed.OcultarUlti:
                AvisoUlti.Ocultar();
                break;
            case EvRed.DatoUtil:
            {
                int i = r.ReadInt32();
                bool primera = r.ReadBoolean();
                PuntoInformacion.MostrarRemoto(i, primera);
                break;
            }
            case EvRed.Secuencia:
                SecuenciaRed.Aplicar(r);   // ascensor, estrellas, ficha, viaje y final: lo mismo que ve el anfitrión
                break;
        }
    }

    // ------------------------------------------------------------ entrada de los invitados
    /// <summary>El invitado pulsó K + L (o tocó su barra llena).</summary>
    public static void PedirIra() { if (actual != null) actual.pedirIra = true; }

    private static void AplicarEntrada(BinaryReader r, int quien)
    {
        Vector2 mover = new Vector2(r.ReadSingle(), r.ReadSingle());
        int golpes = r.ReadByte();
        bool ira = r.ReadBoolean();
        int saltar = 0, arribaP = 0, abajoP = 0;
        if (r.BaseStream.Position + 3 <= r.BaseStream.Length) { saltar = r.ReadByte(); arribaP = r.ReadByte(); abajoP = r.ReadByte(); }
        JugadorCenital j = JugadorCenital.PorIndice(quien);
        if (j != null && j.controlRemoto)
        {
            j.FijarEntradaRemota(mover, golpes);
            if (ira && j.ira != null) j.ira.ActivarRemoto();
            return;
        }
        Muneco m = Muneco.PorIndice(quien);
        if (m != null && m.controlRemoto)
            m.FijarEntradaRemota(mover.x, mover.y > 0.3f, mover.y < -0.3f, saltar, arribaP, abajoP, golpes);
    }

    private void Update()
    {
        if (anfitrion || !RedJuego.EsInvitadoEnPartida) return;

        // El marcador (lo que sigue la cámara) se mueve suave hacia el personaje.
        if (marcador != null && tieneMarcador)
            marcador.position = Vector3.Lerp(marcador.position, objetivoMarcador, 1f - Mathf.Exp(-20f * Time.unscaledDeltaTime));

        bool pausa = gestor != null && (gestor.EstaEnPausa || gestor.PartidaTerminada);
        Keyboard k = Keyboard.current;
        if (!pausa)
        {
            bool enter = k != null && (k[Key.Enter].wasPressedThisFrame || k[Key.NumpadEnter].wasPressedThisFrame);
            if (ControlesTactiles.RepararPulsado()) enter = true;
            if (enter) martillazos++;
            if (fachada)
            {
                // La fachada: saltar (espacio), subir/agarrarse (arriba) y bajar de la repisa (abajo).
                if ((k != null && k[Key.Space].wasPressedThisFrame) || ControlesTactiles.SaltarPulsado()) saltos++;
                if ((k != null && k[Key.UpArrow].wasPressedThisFrame) || ControlesTactiles.ArribaPulsado()) arribasPulsados++;
                bool abajoT = ControlesTactiles.Abajo;
                if ((k != null && (k[Key.S].wasPressedThisFrame || k[Key.DownArrow].wasPressedThisFrame)) || (abajoT && !abajoTactilAntes)) abajosPulsados++;
                abajoTactilAntes = abajoT;
            }
        }

        if (Time.unscaledTime >= proximoEnvio)
        {
            proximoEnvio = Time.unscaledTime + 1f / 30f;
            Vector2 mover = Vector2.zero;
            if (!pausa)
            {
                float x = 0f, y = 0f;
                if (k != null)
                {
                    if (k[Key.A].isPressed || k[Key.LeftArrow].isPressed) x -= 1f;
                    if (k[Key.D].isPressed || k[Key.RightArrow].isPressed) x += 1f;
                    if ((!fachada && k[Key.W].isPressed) || k[Key.UpArrow].isPressed) y += 1f;
                    if (k[Key.S].isPressed || k[Key.DownArrow].isPressed) y -= 1f;
                }
                if (ControlesTactiles.Izquierda) x -= 1f;
                if (ControlesTactiles.Derecha) x += 1f;
                if (ControlesTactiles.Arriba) y += 1f;
                if (ControlesTactiles.Abajo) y -= 1f;
                mover = new Vector2(Mathf.Clamp(x, -1f, 1f), Mathf.Clamp(y, -1f, 1f));
                if (!fachada && mover.sqrMagnitude > 1f) mover.Normalize();
            }
            int golpes = Mathf.Min(martillazos, 3);
            int s = Mathf.Min(saltos, 3), ar = Mathf.Min(arribasPulsados, 3), ab = Mathf.Min(abajosPulsados, 3);
            bool ira = pedirIra;
            martillazos = saltos = arribasPulsados = abajosPulsados = 0;
            pedirIra = false;
            RedJuego.Enviar(MsgRed.Entrada, w =>
            {
                w.Write(mover.x); w.Write(mover.y); w.Write((byte)golpes); w.Write(ira);
                w.Write((byte)s); w.Write((byte)ar); w.Write((byte)ab);
            });
        }

        if (Time.unscaledTime >= proximaLimpieza)
        {
            proximaLimpieza = Time.unscaledTime + 1f;
            OcultarLocales();
        }
    }

    /// <summary>
    /// Invitado: lo que se dibuja fuera del mapa lo manda el anfitrión, así que se ocultan las copias locales que hayan
    /// quedado (para no ver doble). El mapa, el ambiente, el fondo y el espejo se quedan.
    /// </summary>
    private void OcultarLocales()
    {
        PisoCenital p = PisoCenital.Actual;
        Transform mapa = p != null && p.Mapa != null ? p.Mapa.transform : null;
        Transform espejo = EspejoInvitado.Actual != null ? EspejoInvitado.Actual.Raiz : null;
        foreach (SpriteRenderer sr in FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Exclude))
        {
            if (!sr.enabled) continue;
            if (Local(sr.transform, mapa, espejo)) continue;
            sr.enabled = false;
        }
        foreach (TextMesh tm in FindObjectsByType<TextMesh>(FindObjectsInactive.Exclude))
        {
            MeshRenderer mr = tm.GetComponent<MeshRenderer>();
            if (mr == null || !mr.enabled) continue;
            if (Local(tm.transform, mapa, espejo)) continue;
            mr.enabled = false;
        }
    }

    private static bool Local(Transform t, Transform mapa, Transform espejo)
    {
        if (espejo != null && t.IsChildOf(espejo)) return true;
        if (mapa != null && t.IsChildOf(mapa)) return true;
        if (t.GetComponentInParent<AmbienteNivel>(true) != null) return true;
        if (t.GetComponentInParent<AmbienteFachada>(true) != null) return true;
        if (t.GetComponentInParent<FondoParalaje>(true) != null) return true;
        if (t.GetComponentInParent<Camera>(true) != null) return true;
        if (t.GetComponentInParent<Canvas>(true) != null) return true;
        return false;
    }
}

/// <summary>Carteles simples de la red (esperando, desconexión), con el tema del juego.</summary>
public static class AvisoRed
{
    private static string pendiente;
    private static float segundosPendiente;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Iniciar()
    {
        SceneManager.sceneLoaded -= AlCargar;
        SceneManager.sceneLoaded += AlCargar;
    }

    /// <summary>Muestra un mensaje unos segundos (si se está cambiando de escena, aparece en la siguiente).</summary>
    public static void Mostrar(string texto, float segundos)
    {
        pendiente = texto;
        segundosPendiente = segundos;
    }

    private static void AlCargar(Scene s, LoadSceneMode m)
    {
        if (string.IsNullOrEmpty(pendiente)) return;
        Canvas c = CrearCartel(pendiente);
        Object.Destroy(c.gameObject, Mathf.Max(1.5f, segundosPendiente));
        pendiente = null;
    }

    public static Canvas CrearCartel(string texto)
    {
        Canvas canvas = FabricaUIArcade.CrearCanvas("AvisoRed", 950);
        UnityEngine.UI.Image velo = FabricaUIArcade.CrearImagen(canvas.transform, "Franja", null, new Color(0.02f, 0.03f, 0.08f, 0.85f));
        FabricaUIArcade.Centrar(velo.rectTransform, new Vector2(0f, 0f), new Vector2(2400f, 170f));
        UnityEngine.UI.Text t = FabricaUIArcade.CrearTexto(canvas.transform, "Texto", texto, 40, PaletaArcade.Amarillo, TextAnchor.MiddleCenter, 4f, 0f);
        FabricaUIArcade.Centrar(t.rectTransform, Vector2.zero, new Vector2(1800f, 150f));
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        return canvas;
    }
}

