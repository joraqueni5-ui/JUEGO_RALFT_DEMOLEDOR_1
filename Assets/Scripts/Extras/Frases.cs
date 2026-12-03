using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Lo que dicen los personajes en sus globos. Humor de ocurrencias que rompe la cuarta pared, sin groserías.
/// Cada lista se reparte "en bolsa": no se repite una frase hasta haber dicho todas las de esa lista.
/// Para cambiar o agregar frases, solo hay que editar estas listas.
/// </summary>
public static class Frases
{
    public static readonly string[] Inicio =
    {
        "¡Vamos a resolver!", "Otro día, otro edificio que salvar.", "Hoy no se cae nada. Bueno... casi nada.",
        "¿Alguien pidió una reparación express?", "Respira. Tienes un martillo. Todo va a salir bien.",
        "Modo héroe: activado. Modo tarea: postergado.", "Si me ves sudar, es parte del personaje.",
        "Este piso no se repara solo. Créeme, ya lo intenté.", "Que alguien avise al jefe de mantenimiento... ah, soy yo.",
    };

    public static readonly string[] Reparar =
    {
        "¡Como nuevo!", "Arreglado. No pregunten cómo.", "Cinta, fe y un martillo.", "Y esto, niños, es ingeniería.",
        "¡Listo! Ni el demoledor lo nota.", "Reparado con amor... y mucha prisa.", "¡Pum! Arte contemporáneo.",
        "Garantía de por vida. Vida corta, eso sí.", "Mis papás estarían orgullosos. Creo.", "Otro más para el portafolio.",
        "¿Viste eso, cámara? ¡Viste eso!", "Si esto fuera un examen, ya aprobé.",
    };

    public static readonly string[] Bloqueo =
    {
        "¡Hoy no, grandote!", "¡Bloqueado! Toma eso.", "Llegué justo a tiempo, como en las películas.",
        "¡Ese pupitre está bajo mi protección!", "Ni lo intentes, ya lo arreglé.", "¡Reflejos de estudiante en semana de parciales!",
    };

    public static readonly string[] Golpeado =
    {
        "¡Auch! Eso va a dejar marca.", "Okey, eso dolió en la autoestima.", "¡Oye! Sin empujar, que hay fila.",
        "Nota mental: no abrazar al demoledor.", "Estoy bien. Totalmente bien. Solo veo estrellitas.",
        "¿Eso cuenta como clase de educación física?", "¡Mi peinado no!",
    };

    public static readonly string[] Poder =
    {
        "¡Poder! Me siento invencible... por unos segundos.", "¡Esto sí es una beca!", "Gracias, guionista.",
        "¿Esto es legal? Bueno, ya lo agarré.", "¡Power up! Siempre quise decir eso.",
    };

    public static readonly string[] LlegaDemoledor =
    {
        "Ahí viene... con su cara de lunes.", "Ese señor necesita un abrazo. O una terapia.",
        "Tranquilos, tengo un plan. Más o menos.", "¿Por qué siempre rompe lo que acabo de arreglar?",
    };

    public static readonly string[] MiniVencido =
    {
        "¡Fuera de aquí, mini-yo!", "Uno menos. Quedan... muchos.", "Ese era el practicante, ¿no?", "¡Despedido!",
    };

    public static readonly string[] Ocioso =
    {
        "¿Hola? ¿Sigues ahí? El edificio no se arregla mirándolo.", "Podría tomarme un café... pero el demoledor no descansa.",
        "Si me quedo quieto, ¿cuenta como estrategia?", "Pensando en la vida. Y en el ascensor.",
        "Psst... el botón ENTER sirve para reparar. Pasa la voz.", "Esto es incómodo. Tú mirándome, yo mirándote.",
    };

    public static readonly string[] Demoledor =
    {
        "¡HORA DE DEMOLER!", "¡Este edificio es mío!", "¡Yo no rompo, remodelo!", "¡Sal de mi camino, estudiante!",
        "¿Reparar? ¡Qué palabra tan fea!", "¡Mi martillo es mi mejor amigo!",
    };

    public static readonly string[] DemoledorBloqueado =
    {
        "¡Ay, mi mano!", "¡Eso no estaba en el plan!", "¡Tramposo!", "¡Grrr!",
    };

    public static readonly string[] Mini =
    {
        "¡A romper!", "¡Sí, jefe!", "¡Je je je!", "¡Pupitre a la vista!", "¡Por el jefe!",
    };

    // ------------------------------------------------------------ temporada (Navidad / Halloween)
    // Con la temporada activa, 4 de cada 10 frases salen de estas listas.
    private static readonly string[] NavidadInicio =
    {
        "¡Feliz Navidad! Mi regalo: un piso entero sin romper.", "Querido Papá Noel: este año solo quiero aprobar.",
        "Ni en Navidad descansa ese señor...", "Este piso huele a panetón. Y a peligro.",
    };
    private static readonly string[] NavidadReparar =
    {
        "¡Arreglado y con moño!", "¡Jo jo jo! Como nuevo.", "Otro regalo para la U.", "Envuelto y listo para el arbolito.",
    };
    private static readonly string[] NavidadPoder =
    {
        "¡Un regalo! ¿Me porté bien?", "¡Papá Noel sí existe!", "Lo abro ahora, no aguanto hasta el 25.",
    };
    private static readonly string[] NavidadDemoledor =
    {
        "¡JO JO JO, A DEMOLER!", "¡Este año te traje... ESCOMBROS!", "¡Estás en mi lista de traviesos!",
        "¡Navidad, Navidad, todo se va a derrumbar!",
    };
    private static readonly string[] NavidadMini =
    {
        "¡Somos los duendes del jefe!", "¡Jo jo jo, a romper!", "¡A envolver este pupitre... en escombros!",
    };
    private static readonly string[] NavidadLlega =
    {
        "¿Ese es Papá Noel? Ah no, es el demoledor con gorro.", "¡Viene con gorrito, pero no trae regalos!",
    };
    private static readonly string[] HalloweenInicio =
    {
        "Este piso está embrujado... por las deudas de la U.", "¿Dulce o truco? Yo elijo martillo.",
        "Escucho ruidos raros. Ah, es el demoledor.", "Noche de brujas y yo reparando. Típico.",
    };
    private static readonly string[] HalloweenReparar =
    {
        "¡Exorcizado y reparado!", "¡Fuera, fantasmas de la mala construcción!", "Más dulce que un caramelo.",
        "¡Ni las brujas lo arreglan tan rápido!",
    };
    private static readonly string[] HalloweenPoder =
    {
        "¡Dulce! Digo... ¡poder!", "¡Un hechizo de los buenos!", "¿Truco? No, ¡trato hecho!",
    };
    private static readonly string[] HalloweenDemoledor =
    {
        "¡BUUU! ¡A DEMOLER!", "¿Dulce o truco? ¡ESCOMBRO!", "¡Este edificio está maldito... por mí!",
        "¡Mua ja ja, nadie me detiene!",
    };
    private static readonly string[] HalloweenMini =
    {
        "¡Buuu! ¡A romper!", "¡Dulce o truco, pupitre!", "¡Somos los fantasmitas del jefe!",
    };
    private static readonly string[] HalloweenLlega =
    {
        "Ese disfraz de demoledor le queda muy real...", "¡Cuernos y martillo! Mala combinación.",
    };

    /// <summary>La lista de temporada que corresponde a una lista normal (null si no hay o fuera de temporada).</summary>
    private static string[] DeTemporada(string[] lista)
    {
        if (!Temporada.Activa) return null;
        bool n = Temporada.EsNavidad;
        if (lista == Inicio) return n ? NavidadInicio : HalloweenInicio;
        if (lista == Reparar) return n ? NavidadReparar : HalloweenReparar;
        if (lista == Poder) return n ? NavidadPoder : HalloweenPoder;
        if (lista == Demoledor) return n ? NavidadDemoledor : HalloweenDemoledor;
        if (lista == Mini) return n ? NavidadMini : HalloweenMini;
        if (lista == LlegaDemoledor) return n ? NavidadLlega : HalloweenLlega;
        return null;
    }

    // ------------------------------------------------------------ bolsas sin repetición
    private static readonly Dictionary<string[], List<int>> bolsas = new Dictionary<string[], List<int>>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reiniciar() { bolsas.Clear(); }

    /// <summary>Una frase de la lista, sin repetir hasta agotarlas.</summary>
    public static string Una(string[] lista)
    {
        if (lista == null || lista.Length == 0) return "";
        string[] deTemporada = DeTemporada(lista);
        if (deTemporada != null && Random.value < 0.4f) lista = deTemporada;
        List<int> bolsa;
        if (!bolsas.TryGetValue(lista, out bolsa) || bolsa.Count == 0)
        {
            bolsa = new List<int>();
            for (int i = 0; i < lista.Length; i++) bolsa.Add(i);
            bolsas[lista] = bolsa;
        }
        int k = Random.Range(0, bolsa.Count);
        int indice = bolsa[k];
        bolsa.RemoveAt(k);
        return lista[indice];
    }
}
