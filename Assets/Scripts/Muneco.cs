using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// El muñeco (el que hace de Félix). Es el ÚNICO personaje que controla el jugador.
/// Camina sobre las repisas del edificio, salta a la repisa de arriba (ESPACIO o ↑),
/// se deja caer a la de abajo (S) y repara con el martillo, también en el aire.
///
/// Si cae por un hueco por debajo de su sección, rebota hacia arriba con un rato de
/// inmunidad para alcanzar una repisa; si sigue cayendo cuando se acaba, pierde una
/// vida y reaparece en una repisa segura. Si le cae un escombro o choca con el
/// demoledor también pierde una vida.
/// Solo se sostiene si el centro de sus pies está sobre una repisa: si queda
/// colgando del borde, resbala y cae al hueco.
/// </summary>
public class Muneco : PersonajeBase
{
    // ------------------------------------------------------------ varios jugadores (multijugador en la fachada)
    private static readonly System.Collections.Generic.List<Muneco> todos = new System.Collections.Generic.List<Muneco>();
    /// <summary>Todos los muñecos del nivel (1 jugando solo, de 2 a 4 en multijugador).</summary>
    public static System.Collections.Generic.List<Muneco> Todos { get { return todos; } }
    /// <summary>El muñeco que se maneja en ESTE equipo (null en un invitado: ahí todo llega por el espejo).</summary>
    public static Muneco Local
    {
        get
        {
            for (int i = 0; i < todos.Count; i++)
                if (todos[i] != null && !todos[i].controlRemoto && todos[i].enabled && todos[i].gameObject.activeInHierarchy) return todos[i];
            return null;
        }
    }
    /// <summary>Muñeco por número de jugador (0 anfitrión, 1 a 3 invitados).</summary>
    public static Muneco PorIndice(int indice)
    {
        for (int i = 0; i < todos.Count; i++) if (todos[i] != null && todos[i].indiceRed == indice) return todos[i];
        return null;
    }
    /// <summary>Lo de arriba de la pantalla del invitado mientras está desarmado.</summary>
    public const string TextoDesarmado = "¡TE DESARMARON!  UN COMPAÑERO TE ARMA CON 4 MARTILLAZOS";
    /// <summary>Un muñeco perdió una vida (en multijugador lo cuenta GestorJuego por jugador).</summary>
    public static event System.Action<Muneco> AlPerderVida;
    /// <summary>Un compañero lo volvió a armar.</summary>
    public static event System.Action<Muneco> AlRevivir;

    [System.NonSerialized] public int indiceRed;
    [System.NonSerialized] public bool controlRemoto;

    // Entrada que llega por la red (muñeco de un invitado).
    private float remX;
    private bool remArriba, remAbajo;
    private int remSaltar, remArribaPulsado, remAbajoPulsado, remReparar;

    /// <summary>Entrada del invitado que maneja este muñeco.</summary>
    public void FijarEntradaRemota(float x, bool arriba, bool abajo, int saltar, int arribaPulsado, int abajoPulsado, int reparar)
    {
        remX = Mathf.Clamp(x, -1f, 1f);
        remArriba = arriba;
        remAbajo = abajo;
        remSaltar = Mathf.Min(2, remSaltar + saltar);
        remArribaPulsado = Mathf.Min(2, remArribaPulsado + arribaPulsado);
        remAbajoPulsado = Mathf.Min(2, remAbajoPulsado + abajoPulsado);
        remReparar = Mathf.Min(2, remReparar + reparar);
    }

    private static bool Toma(ref int contador)
    {
        if (contador <= 0) return false;
        contador--;
        return true;
    }

    /// <summary>Izquierda/derecha de este muñeco (teclado y táctil, o lo que manda su invitado).</summary>
    private float Lado()
    {
        if (controlRemoto) return remX;
        float l = 0f;
        if (Mantenida(teclaIzquierda) || ControlesTactiles.Izquierda) l -= 1f;
        if (Mantenida(teclaDerecha) || ControlesTactiles.Derecha) l += 1f;
        return l;
    }

    private string SufijoSonido { get { return indiceRed > 0 ? "_" + indiceRed : ""; } }

    [Header("Animaciones")]
    public Sprite[] caminar;
    [Tooltip("Se usa mientras sube de un salto, de espaldas contra la fachada.")]
    public Sprite[] caminarEspaldas;
    public Sprite[] martillo;
    public float cuadrosCaminar = 8f;
    public float cuadrosPorSegundoMartillo = 12f;

    [Header("Reparación")]
    [Tooltip("Distancia máxima a la que alcanza el martillo (una cosa por golpe).")]
    public float radioReparacion = 0.55f;
    [Tooltip("Altura del pecho: desde ahí se busca lo que hay que reparar.")]
    public float alturaPecho = 0.45f;
    public float momentoDeReparacion = 0.15f;
    public float enfriamiento = 0.28f;

    [Header("Repisas")]
    [Tooltip("Segundos que atraviesa la repisa de abajo al pulsar la tecla para bajar.")]
    public float tiempoAtravesar = 0.3f;

    [Header("Caídas")]
    [Tooltip("Cuánto por debajo del piso de su sección cuenta como caída al hueco.")]
    public float margenCaida = 0.7f;
    [Tooltip("Segundos de inmunidad del rebote al caer por un hueco.")]
    public float tiempoInmunidadCaida = 1.4f;

    [Header("Bordes")]
    [Tooltip("Segundos colgando del borde (sin pisar con el centro) antes de resbalar.")]
    public float tiempoParaResbalar = 0.08f;

    [Header("Choque con el demoledor")]
    [Tooltip("Medio ancho y alto de la zona del demoledor que cuenta como choque.")]
    public Vector2 tamanoDemoledor = new Vector2(0.35f, 1.0f);
    [Tooltip("Empujón que recibe al chocar (hacia el costado y hacia abajo).")]
    public Vector2 empujeDemoledor = new Vector2(3f, -4f);

    [Header("Golpes de escombros")]
    [Tooltip("Segundos sin recibir otro golpe después de uno (parpadea).")]
    public float tiempoInvulnerable = 1.5f;
    [Tooltip("Segundos que queda aturdido sin moverse al recibir un golpe.")]
    public float tiempoAturdido = 0.35f;

    /// <summary>Perdió una vida (escombro o caída). El gestor descuenta la vida.</summary>
    public event System.Action Golpeado;

    [Header("Trepar (zonas trepables de la fachada)")]
    [Tooltip("Unidades por segundo al subir o bajar trepando (más lento que caminar).")]
    public float velocidadTrepar = 1.6f;
    [Tooltip("Impulso (lado, altura) al soltarse trepando con el salto.")]
    public Vector2 impulsoSoltarse = new Vector2(3.5f, 5f);
    [Tooltip("Cuadros por segundo de la animación de trepar.")]
    public float cuadrosTrepar = 6f;
    [Tooltip("Animación de trepar (2 a 4 cuadros). Vacía: usa el sprite de espaldas alternando el volteo horizontal.")]
    public Sprite[] animacionTrepar;
    [Tooltip("Segundos entre volteos del sprite de espaldas mientras se mueve trepando.")]
    public float segundosPorVolteo = 0.18f;
    [Tooltip("Distancia horizontal máxima a la repisa donde queda al soltarse arriba o abajo.")]
    public float alcanceRepisaAlSoltar = 1.6f;
    [Tooltip("Segundos sin poder agarrarse de nuevo después de soltarse.")]
    public float esperaParaAgarrar = 0.3f;

    [Header("Controles")]
    public Key teclaIzquierda = Key.A;
    public Key teclaDerecha = Key.D;
    public Key teclaSubir = Key.UpArrow;
    [Tooltip("Bajar a la repisa de abajo.")]
    public Key teclaBajarRepisa = Key.S;
    public Key teclaSaltar = Key.Space;
    public Key teclaReparar = Key.Enter;

    private bool reparando;
    private float finDeReparacion;
    private float siguienteReparacion;
    private float duracionReparacion = 0.33f;
    private EdificioAlto edificio;
    private float finInvulnerable;
    private float finAturdido;
    private bool rebotando;
    private bool abajoTactilAntes;
    private readonly System.Collections.Generic.List<Collider2D> repisasIgnoradas = new System.Collections.Generic.List<Collider2D>();
    private float colgandoDesde = -1f;
    private DemoledorAutomatico demoledor;
    private float empujeHorizontal;
    private bool trepando;
    private ZonaTrepable zonaTrepada;
    private float noAgarrarHasta;
    private float proximoVolteo;
    private bool volteoTrepar;

    /// <summary>Está agarrado a una zona trepable de la fachada.</summary>
    public bool Trepando { get { return trepando; } }

    /// <summary>La sección más alta a la que ya llegó: de ahí para abajo no puede volver.</summary>
    public int SeccionAlcanzada { get; private set; }

    /// <summary>True si un escombro le puede quitar una vida en este momento.</summary>
    public bool PuedeRecibirGolpe { get { return enabled && !desarmado && Time.time >= finInvulnerable && !FuriaFachada.Activa && !IntroFinalJefe.EnCurso; } }

    protected override void Awake()
    {
        base.Awake();
        if (!todos.Contains(this)) todos.Add(this);

        if (martillo != null && martillo.Length > 0)
        {
            duracionReparacion = martillo.Length / Mathf.Max(1f, cuadrosPorSegundoMartillo);
        }
    }

    private void Start()
    {
        edificio = EdificioAlto.Instancia;
        demoledor = Object.FindAnyObjectByType<DemoledorAutomatico>();
    }

    private void OnDisable()
    {
        // Que no quede invisible si se pausa justo en un parpadeo.
        if (dibujo != null) dibujo.enabled = true;
    }

    private void OnDestroy() { todos.Remove(this); }

    private void Update()
    {
        animador.Actualizar(Time.deltaTime);
        if (edificio == null) edificio = EdificioAlto.Instancia;

        if (reparando && Time.time >= finDeReparacion) reparando = false;

        // Dentro de una zona trepable, arriba (o abajo) agarra en vez de saltar.
        ZonaTrepable zonaCerca = colisionador != null ? ZonaTrepable.En(colisionador.bounds.center) : null;
        bool repararAhora, soltarAhora, saltarAhora, arribaMantenida, abajoMantenida, bajarAhora;
        if (controlRemoto)
        {
            // Muñeco de un invitado: lo que manda por la red (los toques de este equipo no son suyos).
            repararAhora = Toma(ref remReparar);
            soltarAhora = Toma(ref remSaltar);
            bool arribaP = Toma(ref remArribaPulsado);
            saltarAhora = soltarAhora | (zonaCerca == null && arribaP);
            arribaMantenida = remArriba;
            abajoMantenida = remAbajo;
            bajarAhora = Toma(ref remAbajoPulsado);
        }
        else
        {
            // Se leen siempre, para que un toque no quede guardado para después.
            repararAhora = Pulsada(teclaReparar) | ControlesTactiles.RepararPulsado();
            soltarAhora = Pulsada(teclaSaltar) | ControlesTactiles.SaltarPulsado();
            saltarAhora = soltarAhora | (zonaCerca == null && (Pulsada(teclaSubir) | ControlesTactiles.ArribaPulsado()));
            arribaMantenida = Mantenida(teclaSubir) || ControlesTactiles.Arriba;
            abajoMantenida = Mantenida(teclaBajarRepisa) || ControlesTactiles.Abajo;
            bool abajoTactil = ControlesTactiles.Abajo;
            bajarAhora = Pulsada(teclaBajarRepisa) || (abajoTactil && !abajoTactilAntes);
            abajoTactilAntes = abajoTactil;
        }

        if (desarmado)
        {
            // Desarmado (multijugador, sin vidas): quieto en su repisa hasta que un compañero lo arme.
            entradaHorizontal = 0f;
            ActualizarDesarmado();
            return;
        }

        if (Time.time < finAturdido)
        {
            // Aturdido: no se mueve ni martilla un instante (solo lo lleva el empujón).
            entradaHorizontal = empujeHorizontal;
        }
        else if (trepando)
        {
            ActualizarTrepar(arribaMantenida, abajoMantenida, soltarAhora);

            if (repararAhora && !reparando && Time.time >= siguienteReparacion)
            {
                StartCoroutine(RutinaMartillar());
            }
        }
        else
        {
            if (zonaCerca != null && !reparando && Time.time >= noAgarrarHasta && (arribaMantenida || abajoMantenida))
                Agarrarse(zonaCerca, arribaMantenida, abajoMantenida);

            if (!trepando)
            {
                Moverse(saltarAhora, bajarAhora);

                if (repararAhora && !reparando && Time.time >= siguienteReparacion)
                {
                    StartCoroutine(RutinaMartillar());
                }
            }
        }

        GestorAudio.Bucle("poder_muneco" + SufijoSonido, Snd.PoderActivoBucle, Time.time < finPoderSonido);
        GestorAudio.Bucle("aturdido_muneco" + SufijoSonido, Snd.AturdidoBucle, Time.time < finAturdido);
        RevisarRepisaPisada();
        RevisarBorde();
        RevisarChoqueConDemoledor();
        RevisarCaida();
        ActualizarAnimacion();
        ActualizarParpadeo();
    }

    // ------------------------------------------------------------ trepar
    /// <summary>Hasta dónde puede subir una zona: no más arriba de la cornisa del demoledor.</summary>
    private float TopeTrepar(Bounds zona)
    {
        float tope = zona.max.y;
        if (edificio != null) tope = Mathf.Min(tope, edificio.AlturaCornisa(edificio.SeccionActual) - 0.1f);
        return tope;
    }

    private void Agarrarse(ZonaTrepable zona, bool arriba, bool abajo)
    {
        Bounds zb = zona.Area.bounds;
        float pies = colisionador.bounds.min.y;
        bool puedeSubir = pies < TopeTrepar(zb) - 0.15f;
        bool puedeBajar = pies > zb.min.y + 0.15f;
        if (!((arriba && puedeSubir) || (abajo && puedeBajar))) return;

        trepando = true;
        zonaTrepada = zona;
        usaGravedad = false;
        enSuelo = false;
        entradaHorizontal = 0f;
        cuerpo.gravityScale = 0f;
        cuerpo.linearVelocity = Vector2.zero;
        DejarDeAtravesar();
        colisionador.excludeLayers = capaSuelo;   // trepando no choca con repisas ni suelo

        Vector3 p = new Vector3(zona.PuntoAgarreX, transform.position.y, transform.position.z);
        transform.position = p;
        cuerpo.position = p;
        volteoTrepar = false;
        proximoVolteo = Time.time + segundosPorVolteo;
    }

    private void ActualizarTrepar(bool arriba, bool abajo, bool soltar)
    {
        if (zonaTrepada == null || zonaTrepada.Area == null || !zonaTrepada.isActiveAndEnabled) { TerminarTrepar(); return; }

        // Salto: se suelta hacia el costado.
        if (soltar && !reparando)
        {
            float lado = Mathf.Round(Lado());
            if (lado == 0f) lado = mirandoDerecha ? 1f : -1f;
            mirandoDerecha = lado > 0f;
            TerminarTrepar();
            cuerpo.linearVelocity = new Vector2(lado * impulsoSoltarse.x, impulsoSoltarse.y);
            return;
        }

        Bounds zb = zonaTrepada.Area.bounds;
        float v = 0f;
        if (arriba) v += 1f;
        if (abajo) v -= 1f;
        if (reparando) v = 0f;

        float pies = colisionador.bounds.min.y;
        if (v > 0f && pies >= TopeTrepar(zb) - 0.02f) { SoltarEnRepisa(true, zb); return; }
        if (v < 0f && pies <= zb.min.y + 0.02f) { SoltarEnRepisa(false, zb); return; }

        cuerpo.linearVelocity = new Vector2(0f, v * velocidadTrepar);
        if (v != 0f && Time.time >= proximoPasoSonido)
        {
            GestorAudio.Reproducir(Snd.Trepar);
            proximoPasoSonido = Time.time + 0.3f;
        }
    }

    private float proximoPasoSonido, finPoderSonido;
    private bool pasoAlternoSonido;

    /// <summary>Al llegar arriba o abajo de la zona queda sobre la repisa cercana (o sobre la vereda abajo).</summary>
    private void SoltarEnRepisa(bool arriba, Bounds zona)
    {
        Vector2 pos = transform.position;
        RepisaEdificio r = edificio != null ? edificio.RepisaMasCercana(pos, alcanceRepisaAlSoltar, arriba ? 0.4f : 0.1f) : null;
        Vector3 destino = transform.position;
        if (r != null) destino = new Vector3(r.CentroX, r.Superficie + 0.03f, transform.position.z);
        else if (!arriba) destino = new Vector3(transform.position.x, zona.min.y + 0.03f, transform.position.z);

        TerminarTrepar();
        Colocar(destino);
    }

    private void TerminarTrepar()
    {
        if (!trepando) return;
        trepando = false;
        zonaTrepada = null;
        usaGravedad = true;
        if (colisionador != null) colisionador.excludeLayers = 0;
        if (cuerpo != null)
        {
            cuerpo.gravityScale = gravedadBase;
            cuerpo.linearVelocity = Vector2.zero;
        }
        noAgarrarHasta = Time.time + esperaParaAgarrar;
    }

    /// <summary>Se acabó el suelo bajo sus pies (la vereda se derrumbó): cae al vacío y pierde una vida.</summary>
    public void CaerAlVacioForzado()
    {
        GestorAudio.Reproducir(Snd.CaidaVacio);
        TerminarTrepar();
        rebotando = true;
        finInvulnerable = 0f;
    }

    // ------------------------------------------------------------ movimiento
    private void Moverse(bool saltar, bool bajar)
    {
        float direccion = Lado();
        if (!reparando && direccion != 0f) mirandoDerecha = direccion > 0f;

        // Martillando en una repisa se queda quieto; en el aire sigue su salto.
        entradaHorizontal = reparando && enSuelo ? 0f : direccion;

        // Pasos mientras camina por una repisa.
        if (enSuelo && !reparando && direccion != 0f && Time.time >= proximoPasoSonido)
        {
            GestorAudio.Reproducir(pasoAlternoSonido ? Snd.Paso2 : Snd.Paso1);
            pasoAlternoSonido = !pasoAlternoSonido;
            proximoPasoSonido = Time.time + 0.28f;
        }

        if (reparando) return;

        // Salto cómodo de plataformas: vale apretar un instante antes de caer en la repisa (buffer)
        // y un instante después de salir del borde (coyote). No salta mientras atraviesa una repisa subiendo.
        if (enSuelo) ultimoEnSuelo = Time.time;
        if (saltar) pedidoSalto = Time.time;
        bool pidio = Time.time - pedidoSalto <= bufferSalto;
        bool puede = (enSuelo || Time.time - ultimoEnSuelo <= tiempoCoyote) && cuerpo.linearVelocity.y <= 0.5f;
        if (pidio && puede)
        {
            cuerpo.linearVelocity = new Vector2(cuerpo.linearVelocity.x, fuerzaSalto);
            enSuelo = false;
            pedidoSalto = -10f;
            ultimoEnSuelo = -10f;
            GestorAudio.Reproducir(Snd.Salto);
        }
        else if (bajar && enSuelo) AtravesarRepisa();
    }

    [Header("Salto de plataformas")]
    [Tooltip("Segundos después de salir de un borde en los que todavía se puede saltar.")]
    public float tiempoCoyote = 0.1f;
    [Tooltip("Segundos que se guarda el salto si se aprieta justo antes de aterrizar.")]
    public float bufferSalto = 0.13f;
    private float ultimoEnSuelo = -10f, pedidoSalto = -10f;

    /// <summary>Se deja caer a través de la repisa que pisa (no la primera fila de su sección).</summary>
    private void AtravesarRepisa()
    {
        if (colisionador == null) return;
        RepisaEdificio repisa = RepisaBajoLosPies();
        if (repisa == null || repisa.colision == null)
        {
            // Andamio entre repisas o escalón de la planta baja.
            Bounds caja = colisionador.bounds;
            PlataformaFachada plat = PlataformasFachada.Bajo(new Vector2(caja.center.x, caja.min.y + 0.02f), margenSuelo + 0.05f, capaSuelo);
            if (plat == null || plat.caja == null) return;
            if (plat.piso >= 0 && edificio != null && plat.piso == edificio.PrimerPisoDeSeccion(SeccionAlcanzada)) return;
            StartCoroutine(RutinaAtravesar(plat.caja));
            return;
        }
        if (edificio != null && repisa.piso == edificio.PrimerPisoDeSeccion(SeccionAlcanzada)) return;

        StartCoroutine(RutinaAtravesar(repisa.colision));
    }

    private IEnumerator RutinaAtravesar(Collider2D repisa)
    {
        Ignorar(repisa);
        cuerpo.linearVelocity = new Vector2(cuerpo.linearVelocity.x, -1.5f);
        yield return new WaitForSeconds(tiempoAtravesar);
        DejarDeAtravesar();
    }

    /// <summary>Deja de chocar un rato con una repisa (para atravesarla o resbalar de ella).</summary>
    private void Ignorar(Collider2D repisa)
    {
        if (repisa == null || colisionador == null || repisasIgnoradas.Contains(repisa)) return;
        Physics2D.IgnoreCollision(colisionador, repisa, true);
        repisasIgnoradas.Add(repisa);
    }

    /// <summary>Vuelve a chocar con las repisas que estaba atravesando.</summary>
    private void DejarDeAtravesar()
    {
        for (int i = 0; i < repisasIgnoradas.Count; i++)
        {
            if (repisasIgnoradas[i] != null && colisionador != null)
                Physics2D.IgnoreCollision(colisionador, repisasIgnoradas[i], false);
        }
        repisasIgnoradas.Clear();
    }

    /// <summary>
    /// Si está apoyado en una repisa pero el centro de sus pies no la pisa (colgando
    /// del borde del hueco), resbala: deja de chocar con esa repisa y cae.
    /// </summary>
    private void RevisarBorde()
    {
        if (trepando) { colgandoDesde = -1f; return; }
        bool apoyado = !enSuelo && Mathf.Abs(cuerpo.linearVelocity.y) < 0.05f;
        if (!apoyado)
        {
            colgandoDesde = -1f;
            return;
        }

        if (colgandoDesde < 0f) colgandoDesde = Time.time;
        if (Time.time - colgandoDesde < tiempoParaResbalar) return;

        Bounds caja = colisionador.bounds;
        System.Collections.Generic.List<Collider2D> tocadas = ConsultasFisica.Caja(new Vector2(caja.center.x, caja.min.y - 0.03f),
            new Vector2(caja.size.x, 0.06f), 0f, capaSuelo);
        bool resbalo = false;
        for (int i = 0; i < tocadas.Count; i++)
        {
            if (tocadas[i] == null || (tocadas[i].GetComponent<RepisaEdificio>() == null && tocadas[i].GetComponent<PlataformaFachada>() == null)) continue;
            Ignorar(tocadas[i]);
            resbalo = true;
        }
        if (resbalo)
        {
            colgandoDesde = -1f;
            StartCoroutine(VolverAChocar());
        }
    }

    private IEnumerator VolverAChocar()
    {
        yield return new WaitForSeconds(0.3f);
        DejarDeAtravesar();
    }

    /// <summary>Si toca al demoledor pierde una vida y sale empujado.</summary>
    private void RevisarChoqueConDemoledor()
    {
        if (demoledor == null || !demoledor.isActiveAndEnabled || !PuedeRecibirGolpe) return;

        Vector2 d = demoledor.transform.position;
        Bounds caja = colisionador.bounds;
        bool tocaX = caja.max.x > d.x - tamanoDemoledor.x && caja.min.x < d.x + tamanoDemoledor.x;
        bool tocaY = caja.max.y > d.y && caja.min.y < d.y + tamanoDemoledor.y;
        if (!tocaX || !tocaY) return;

        RecibirGolpe();
        float lado = transform.position.x < d.x ? -1f : 1f;
        empujeHorizontal = lado * empujeDemoledor.x / Mathf.Max(0.01f, velocidad);
        cuerpo.linearVelocity = new Vector2(lado * empujeDemoledor.x, empujeDemoledor.y);
    }

    /// <summary>La repisa sobre la que está parado (o null).</summary>
    private RepisaEdificio RepisaBajoLosPies()
    {
        if (colisionador == null) return null;
        Bounds caja = colisionador.bounds;
        Vector2 origen = new Vector2(caja.center.x, caja.min.y + 0.02f);
        System.Collections.Generic.List<RaycastHit2D> golpes = ConsultasFisica.Rayo(origen, Vector2.down, margenSuelo + 0.05f, capaSuelo);
        for (int i = 0; i < golpes.Count; i++)
        {
            if (golpes[i].collider == null || golpes[i].collider == colisionador) continue;
            RepisaEdificio r = golpes[i].collider.GetComponent<RepisaEdificio>();
            if (r != null) return r;
        }
        return null;
    }

    /// <summary>Al pisar una repisa de una sección nueva (ya habilitada), esa pasa a ser su piso.</summary>
    private void RevisarRepisaPisada()
    {
        if (!enSuelo || edificio == null) return;

        RepisaEdificio r = RepisaBajoLosPies();
        if (r == null) return;

        rebotando = false;
        if (r.seccion > SeccionAlcanzada && r.seccion <= edificio.SeccionActual) SeccionAlcanzada = r.seccion;
    }

    // ------------------------------------------------------------ caídas
    private void RevisarCaida()
    {
        if (edificio == null || cuerpo == null) return;

        // Con la vereda firme, caer no cuesta una vida: aterriza en la vereda. Trepando tampoco se cae.
        if (trepando || edificio.VeredaFirme || desarmado) { rebotando = false; return; }

        float piso = edificio.PisoSeccion(SeccionAlcanzada);
        if (transform.position.y >= piso - margenCaida || cuerpo.linearVelocity.y > 0f) return;

        if (!rebotando)
        {
            // Primera vez: rebote con inmunidad para que alcance una repisa.
            rebotando = true;
            finInvulnerable = Time.time + tiempoInmunidadCaida;
            Rebotar(piso);
        }
        else if (Time.time < finInvulnerable)
        {
            Rebotar(piso);
        }
        else
        {
            PerderVidaPorCaida();
        }
    }

    /// <summary>Lo lanza hacia arriba lo justo para volver a la altura de las repisas.</summary>
    private void Rebotar(float piso)
    {
        float gravedad = Mathf.Abs(Physics2D.gravity.y) * gravedadBase;
        float subir = Mathf.Max(0.5f, piso + 0.6f - transform.position.y);
        float velocidadY = Mathf.Min(17f, Mathf.Sqrt(2f * gravedad * subir));
        cuerpo.linearVelocity = new Vector2(cuerpo.linearVelocity.x, velocidadY);
    }

    private void PerderVidaPorCaida()
    {
        GestorAudio.Reproducir(Snd.CaidaVacio);
        rebotando = false;
        finInvulnerable = Time.time + tiempoInvulnerable;
        if (Golpeado != null) Golpeado();
        if (AlPerderVida != null) AlPerderVida(this);
        if (!enabled) return;   // se acabó la partida

        RepisaEdificio segura = edificio.RepisaSegura(SeccionAlcanzada, transform.position.x);
        Vector3 destino = segura != null
            ? new Vector3(segura.CentroX, segura.Superficie + 0.02f, transform.position.z)
            : new Vector3(transform.position.x, edificio.PisoSeccion(SeccionAlcanzada) + 0.02f, transform.position.z);
        Colocar(destino);
    }

    // ------------------------------------------------------------ golpes
    /// <summary>Lo vuelve invulnerable 'segundos' (poder): parpadea y no recibe golpes.</summary>
    public void DarInvulnerabilidad(float segundos)
    {
        finInvulnerable = Mathf.Max(finInvulnerable, Time.time + Mathf.Max(0f, segundos));
        finPoderSonido = Mathf.Max(finPoderSonido, Time.time + Mathf.Max(0f, segundos));
    }

    /// <summary>Centro del cuerpo, para detectar contactos (palomas, poderes).</summary>
    public Vector2 CentroCuerpo { get { return (Vector2)transform.position + Vector2.up * 0.5f; } }

    /// <summary>Le cae un escombro: avisa al gestor, queda aturdido y parpadea un rato.</summary>
    public void RecibirGolpe()
    {
        if (!PuedeRecibirGolpe) return;
        if (trepando) TerminarTrepar();   // un golpe lo suelta

        finInvulnerable = Time.time + tiempoInvulnerable;
        finAturdido = Time.time + tiempoAturdido;
        empujeHorizontal = 0f;
        GestorAudio.Reproducir(Snd.RecibirDano);
        if (Golpeado != null) Golpeado();
        if (AlPerderVida != null) AlPerderVida(this);
    }

    /// <summary>Lo deja en 'posicion', quieto y sin parpadear (al reiniciar la partida).</summary>
    public void Reaparecer(Vector3 posicion)
    {
        StopAllCoroutines();
        TerminarTrepar();
        DejarDeAtravesar();
        reparando = false;
        rebotando = false;
        finInvulnerable = 0f;
        finAturdido = 0f;
        SeccionAlcanzada = 0;
        if (desarmado) { desarmado = false; golpesRevivir = 0; OcultarDesarmado(); }
        Colocar(posicion);
        if (dibujo != null) dibujo.enabled = true;
    }

    private void Colocar(Vector3 posicion)
    {
        entradaHorizontal = 0f;
        transform.position = posicion;
        if (cuerpo != null)
        {
            cuerpo.position = posicion;
            cuerpo.linearVelocity = Vector2.zero;
        }
    }

    private void ActualizarParpadeo()
    {
        if (dibujo == null) return;
        bool parpadeando = Time.time < finInvulnerable && !FuriaFachada.Activa;   // con la furia brilla, no parpadea
        dibujo.enabled = !parpadeando || Mathf.FloorToInt(Time.time * 12f) % 2 == 0;
    }

    // ------------------------------------------------------------ martillo
    private IEnumerator RutinaMartillar()
    {
        reparando = true;
        siguienteReparacion = Time.time + enfriamiento;
        finDeReparacion = Time.time + duracionReparacion;

        yield return new WaitForSeconds(momentoDeReparacion);
        GestorAudio.Reproducir(Snd.Martillazo);

        if (edificio == null) edificio = EdificioAlto.Instancia;
        // Multijugador: un compañero desarmado al alcance se vuelve a armar a martillazos (4).
        Vector2 pechoPropio = (Vector2)transform.position + new Vector2(0f, alturaPecho);
        for (int i = 0; i < todos.Count; i++)
        {
            Muneco otro = todos[i];
            if (otro == null || otro == this || !otro.desarmado) continue;
            if (Vector2.Distance(pechoPropio, otro.CentroCuerpo) > radioReparacion + 0.6f) continue;
            EfectoMartillo.Golpe(otro.CentroCuerpo, 60);
            otro.MartillazoRevivir();
            yield break;
        }
        if (edificio != null)
        {
            Vector2 pecho = pechoPropio;
            if (edificio.RepararMasCercano(pecho, radioReparacion))
            {
                Progreso.Sumar("reparaciones");
                EfectoMartillo.Golpe(pecho + Vector2.up * 0.1f, 60);
                FuriaFachada.AlReparar();
                // Con la furia el martillazo arregla de más: termina esa ventana y las de al lado.
                if (FuriaFachada.Activa)
                    for (int i = 0; i < 3; i++) edificio.RepararMasCercano(pecho, radioReparacion * 2.4f);
            }
        }
    }

    // ------------------------------------------------------------ personaje elegido
    /// <summary>El sprite que se ve (el del personaje elegido, si se aplicó).</summary>
    public SpriteRenderer Dibujo { get { return dibujo; } }

    /// <summary>
    /// El muñeco de la fachada pasa a ser el personaje elegido (como en los pisos): sus cuadros de caminar, de espaldas
    /// y de martillo, al mismo alto en pantalla que el muñeco original y con los pies en el mismo lugar. Así ya no parece
    /// "otro demoledor" y en multijugador cada uno se ve con su personaje.
    /// </summary>
    public void AplicarPersonaje(Personajes.Ficha f)
    {
        if (f == null) return;
        Sprite[] de = Personajes.SerieFluida(f, "derecha"), ar = Personajes.SerieFluida(f, "arriba"), ma = Personajes.SerieFluida(f, "martillo");
        if (de == null || de.Length == 0 || ma == null || ma.Length == 0) return;
        SpriteRenderer original = GetComponent<SpriteRenderer>();
        if (original == null) original = dibujo;
        if (original == null) return;

        // Medidas del muñeco original (en el espacio del muñeco).
        Sprite antes = caminar != null && caminar.Length > 0 && caminar[0] != null ? caminar[0] : original.sprite;
        Vector3 esc0 = original.transform == transform ? Vector3.one : original.transform.localScale;
        float alto0 = antes != null ? antes.bounds.size.y * Mathf.Abs(esc0.y) : 1.2f;
        float pies0 = antes != null ? antes.bounds.min.y * Mathf.Abs(esc0.y) : 0f;
        float centro0 = antes != null ? antes.bounds.center.x * Mathf.Abs(esc0.x) : 0f;

        // El nuevo dibujo va en un hijo (así se puede escalar sin tocar el colisionador del muñeco).
        Transform hijo = transform.Find("DibujoPersonaje");
        SpriteRenderer nuevo = hijo != null ? hijo.GetComponent<SpriteRenderer>() : null;
        if (nuevo == null)
        {
            GameObject g = new GameObject("DibujoPersonaje");
            g.transform.SetParent(transform, false);
            nuevo = g.AddComponent<SpriteRenderer>();
        }
        nuevo.sortingLayerID = original.sortingLayerID;
        nuevo.sortingOrder = original.sortingOrder;
        nuevo.sharedMaterial = original.sharedMaterial;
        nuevo.spriteSortPoint = original.spriteSortPoint;
        nuevo.sprite = de[0];
        float k = alto0 / Mathf.Max(0.01f, de[0].bounds.size.y) * Mathf.Max(0.8f, f.escalaAltura);
        nuevo.transform.localScale = new Vector3(k, k, 1f);
        nuevo.transform.localPosition = new Vector3(centro0 - de[0].bounds.center.x * k, pies0 - de[0].bounds.min.y * k, 0f);
        if (original != nuevo) original.enabled = false;

        caminar = de;
        caminarEspaldas = ar != null && ar.Length > 0 ? ar : de;
        animacionTrepar = ar != null && ar.Length > 1 ? ar : null;
        martillo = ma;
        cuadrosCaminar *= Personajes.FactorCuadros(de) / Mathf.Max(0.01f, factorCuadrosAplicado);
        cuadrosPorSegundoMartillo *= Personajes.FactorCuadros(ma) / Mathf.Max(0.01f, factorMartilloAplicado);
        factorCuadrosAplicado = Personajes.FactorCuadros(de);
        factorMartilloAplicado = Personajes.FactorCuadros(ma);
        duracionReparacion = martillo.Length / Mathf.Max(1f, cuadrosPorSegundoMartillo);
        dibujo = nuevo;
        animador = new AnimadorSprites(nuevo);
        animador.MostrarCuadroFijo(caminar, 0);
    }

    private float factorCuadrosAplicado = 1f, factorMartilloAplicado = 1f;

    // ------------------------------------------------------------ desarmado y revivir (multijugador)
    public const int GolpesParaRevivir = 4;
    private bool desarmado;
    private int golpesRevivir;
    private TextMesh textoRevivir;

    /// <summary>Se quedó sin vidas en multijugador: tirado en su repisa hasta que un compañero lo arme.</summary>
    public bool Desarmado { get { return desarmado; } }

    /// <summary>Lo deja desarmado (lo llama GestorJuego cuando se queda sin vidas en multijugador).</summary>
    public void Desarmar()
    {
        if (desarmado) return;
        desarmado = true;
        golpesRevivir = 0;
        StopAllCoroutines();
        reparando = false;
        TerminarTrepar();
        // Queda en una repisa firme de su sección (no cae al vacío mientras espera).
        if (edificio == null) edificio = EdificioAlto.Instancia;
        RepisaEdificio segura = edificio != null ? edificio.RepisaSegura(SeccionAlcanzada, transform.position.x) : null;
        if (segura != null && !enSuelo) Colocar(new Vector3(segura.CentroX, segura.Superficie + 0.02f, transform.position.z));
        entradaHorizontal = 0f;
        GestorAudio.Reproducir(SndExtra.GolpeFuerteJugador);
        TextoFlotante.Mostrar(CentroCuerpo + Vector2.up * 0.9f, "¡DESARMADO!", new Color(1f, 0.4f, 0.35f), 1.8f);
        if (textoRevivir == null)
        {
            textoRevivir = Provisional.CrearTexto(transform, "TextoRevivir", "", 0.2f, new Color(1f, 0.9f, 0.3f), 300);
            textoRevivir.transform.localPosition = new Vector3(0f, 1.45f, 0f);
        }
        textoRevivir.gameObject.SetActive(true);
    }

    /// <summary>Un compañero le dio un martillazo: a los 4 vuelve a estar armado (con 1 vida).</summary>
    public void MartillazoRevivir()
    {
        if (!desarmado) return;
        golpesRevivir++;
        GestorAudio.Reproducir(Snd.ObjetoReparado, 0.7f, 0.8f + golpesRevivir * 0.12f);
        if (golpesRevivir < GolpesParaRevivir) return;
        desarmado = false;
        golpesRevivir = 0;
        finInvulnerable = Time.time + 2.5f;
        OcultarDesarmado();
        TextoFlotante.Mostrar(CentroCuerpo + Vector2.up * 0.9f, "¡DE VUELTA!", new Color(0.4f, 1f, 0.5f), 1.8f);
        GestorAudio.Reproducir(SndExtra.IraLista, 0.8f);
        if (AlRevivir != null) AlRevivir(this);
    }

    private void OcultarDesarmado()
    {
        if (textoRevivir != null) textoRevivir.gameObject.SetActive(false);
        if (dibujo != null) { dibujo.color = Color.white; dibujo.transform.localRotation = Quaternion.identity; }
    }

    private void ActualizarDesarmado()
    {
        if (cuerpo != null) cuerpo.linearVelocity = new Vector2(0f, Mathf.Min(0f, cuerpo.linearVelocity.y));
        if (dibujo == null) return;
        dibujo.enabled = true;
        animador.MostrarCuadroFijo(caminar, 0);
        dibujo.transform.localRotation = Quaternion.Euler(0f, 0f, mirandoDerecha ? 90f : -90f);
        float pulso = 0.5f + 0.5f * Mathf.Sin(Time.time * 4f);
        dibujo.color = Color.Lerp(new Color(0.55f, 0.55f, 0.6f), new Color(0.8f, 0.8f, 0.85f), pulso);
        if (textoRevivir != null)
        {
            textoRevivir.text = "¡ÁRMAME!  " + golpesRevivir + "/" + GolpesParaRevivir;
            textoRevivir.color = Color.Lerp(new Color(1f, 0.9f, 0.3f), Color.white, pulso);
        }
    }

    // ------------------------------------------------------------ dibujo
    private void ActualizarAnimacion()
    {
        if (dibujo == null) return;

        if (reparando)
        {
            dibujo.flipX = false;
            animador.Reproducir(martillo, cuadrosPorSegundoMartillo, false, false);
            return;
        }

        if (trepando)
        {
            bool mueve = Mathf.Abs(cuerpo.linearVelocity.y) > 0.05f;
            if (animacionTrepar != null && animacionTrepar.Length > 1)
            {
                dibujo.flipX = false;
                if (mueve) animador.Reproducir(animacionTrepar, cuadrosTrepar, true, false);
                else animador.MostrarCuadroFijo(animacionTrepar, 0);
            }
            else if (caminarEspaldas != null && caminarEspaldas.Length > 0)
            {
                // De espaldas contra la fachada: alterna el volteo mientras se mueve y queda quieto si no.
                animador.MostrarCuadroFijo(caminarEspaldas, 0);
                if (mueve && Time.time >= proximoVolteo)
                {
                    volteoTrepar = !volteoTrepar;
                    proximoVolteo = Time.time + segundosPorVolteo;
                }
                dibujo.flipX = volteoTrepar;
            }
            return;
        }

        if (!enSuelo)
        {
            // Subiendo: de espaldas contra la fachada. Bajando: el cuadro de caminar con el pie arriba.
            if (cuerpo.linearVelocity.y > 0.1f && caminarEspaldas != null && caminarEspaldas.Length > 1)
            {
                dibujo.flipX = false;
                animador.MostrarCuadroFijo(caminarEspaldas, 1);
            }
            else
            {
                dibujo.flipX = !mirandoDerecha;
                animador.MostrarCuadroFijo(caminar, 2);
            }
            return;
        }

        dibujo.flipX = !mirandoDerecha;
        if (Mathf.Abs(entradaHorizontal) > 0.01f) animador.Reproducir(caminar, cuadrosCaminar, true, false);
        else animador.MostrarCuadroFijo(caminar, 0);
    }

    // ------------------------------------------------------------ entrada
    /// <summary>Tecla del teclado pulsada en este cuadro (sin fallar si no hay teclado, como en Android).</summary>
    private static bool Pulsada(Key tecla)
    {
        return Keyboard.current != null && Keyboard.current[tecla].wasPressedThisFrame;
    }

    /// <summary>Tecla del teclado mantenida (sin fallar si no hay teclado, como en Android).</summary>
    private static bool Mantenida(Key tecla)
    {
        return Keyboard.current != null && Keyboard.current[tecla].isPressed;
    }
}
