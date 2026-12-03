using UnityEngine;

/// <summary>Temas de temporada del juego.</summary>
public enum TemaTemporada { Normal = 0, Navidad = 1, Halloween = 2 }

/// <summary>
/// Temporadas: el juego se ambienta solo según la fecha del dispositivo.
///   Navidad   del 1 de diciembre al 6 de enero (Reyes)
///   Halloween del 24 de octubre al 2 de noviembre (Día de Difuntos)
/// En OPCIONES → CONTROLES → TEMPORADA se puede dejar en AUTOMÁTICA (por fecha) o forzar NORMAL, NAVIDAD o HALLOWEEN
/// (para probarlo o presentarlo en cualquier fecha). En multijugador el invitado usa la temporada del anfitrión.
///
/// Qué cambia (cada parte consulta esta clase): menú de inicio (logo, adornos, gorros, música y ambiente), clima en
/// pantalla (nieve, hojas, murciélagos), decoración de cada piso, luz, gorros de personajes y villanos, lazo de los
/// potenciadores, chispas al romper cosas, frases, sonidos y música. La historia del juego no se toca.
/// El arte está en Resources/Extras/Temporada (Tools/generar_temporadas.py) y el sonido en MusicaExtra y SonidosExtra
/// (Tools/generar_audio_temporadas.py).
/// </summary>
public static class Temporada
{
    /// <summary>Lo que eligió el jugador en las opciones.</summary>
    public enum Preferencia { Automatica = 0, Normal = 1, Navidad = 2, Halloween = 3 }

    private const string Clave = "opciones.temporada";

    /// <summary>Avisa cuando cambia la temporada (opciones o la que manda el anfitrión).</summary>
    public static event System.Action Cambio;

    private static bool hayRemoto;
    private static TemaTemporada remoto;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reiniciar()
    {
        Cambio = null;
        hayRemoto = false;
    }

    public static Preferencia Elegida
    {
        get { return (Preferencia)Mathf.Clamp(PlayerPrefs.GetInt(Clave, 0), 0, 3); }
        set
        {
            if (value == Elegida) return;
            PlayerPrefs.SetInt(Clave, (int)value);
            PlayerPrefs.Save();
            Avisar();
        }
    }

    /// <summary>La temporada que corresponde a una fecha.</summary>
    public static TemaTemporada PorFecha(System.DateTime d)
    {
        if (d.Month == 12 || (d.Month == 1 && d.Day <= 6)) return TemaTemporada.Navidad;
        if ((d.Month == 10 && d.Day >= 24) || (d.Month == 11 && d.Day <= 2)) return TemaTemporada.Halloween;
        return TemaTemporada.Normal;
    }

    public static TemaTemporada PorFechaDeHoy { get { return PorFecha(System.DateTime.Now); } }

    /// <summary>La temporada en uso ahora mismo.</summary>
    public static TemaTemporada Actual
    {
        get
        {
            if (hayRemoto && RedJuego.EsInvitado) return remoto;   // el invitado ve lo mismo que el anfitrión (desde la sala de espera)
            switch (Elegida)
            {
                case Preferencia.Normal: return TemaTemporada.Normal;
                case Preferencia.Navidad: return TemaTemporada.Navidad;
                case Preferencia.Halloween: return TemaTemporada.Halloween;
                default: return PorFechaDeHoy;
            }
        }
    }

    public static bool Activa { get { return Actual != TemaTemporada.Normal; } }
    public static bool EsNavidad { get { return Actual == TemaTemporada.Navidad; } }
    public static bool EsHalloween { get { return Actual == TemaTemporada.Halloween; } }

    /// <summary>Multijugador: el invitado recibe la temporada del anfitrión.</summary>
    public static void FijarRemoto(TemaTemporada tema)
    {
        bool cambio = !hayRemoto || remoto != tema;
        hayRemoto = true;
        remoto = tema;
        if (cambio) Avisar();
    }

    /// <summary>Terminó la sesión multijugador: vuelve la temporada propia.</summary>
    public static void QuitarRemoto()
    {
        if (!hayRemoto) return;
        hayRemoto = false;
        Avisar();
    }

    private static void Avisar()
    {
        GestorAudio.RefrescarTemporada();   // la música y el ambiente del menú cambian al momento
        if (Cambio == null) return;
        foreach (System.Delegate d in Cambio.GetInvocationList())
        {
            try { ((System.Action)d)(); }
            catch (System.Exception e) { Debug.LogWarning("[Temporada] " + e.Message); }
        }
    }

    // ------------------------------------------------------------ textos
    public static string Nombre(TemaTemporada t)
    {
        switch (t)
        {
            case TemaTemporada.Navidad: return "NAVIDAD";
            case TemaTemporada.Halloween: return "HALLOWEEN";
            default: return "NORMAL";
        }
    }

    public static string TextoPreferencia(Preferencia p)
    {
        switch (p)
        {
            case Preferencia.Normal: return "NORMAL";
            case Preferencia.Navidad: return "NAVIDAD";
            case Preferencia.Halloween: return "HALLOWEEN";
            default: return "AUTO: " + Nombre(PorFechaDeHoy);
        }
    }

    /// <summary>Lema bajo el logotipo del menú.</summary>
    public static string Edicion
    {
        get
        {
            if (EsNavidad) return "¡EDICIÓN NAVIDEÑA!";
            if (EsHalloween) return "¡EDICIÓN HALLOWEEN!";
            return "";
        }
    }

    /// <summary>Saludo en la pantalla final.</summary>
    public static string Saludo
    {
        get
        {
            if (EsNavidad) return "¡FELIZ NAVIDAD Y PRÓSPERO AÑO NUEVO!";
            if (EsHalloween) return "¡FELIZ HALLOWEEN!";
            return "";
        }
    }

    // ------------------------------------------------------------ arte
    private static string Carpeta
    {
        get
        {
            switch (Actual)
            {
                case TemaTemporada.Navidad: return "Temporada/Navidad/";
                case TemaTemporada.Halloween: return "Temporada/Halloween/";
                default: return null;
            }
        }
    }

    /// <summary>Un sprite de la temporada actual (null fuera de temporada o si falta).</summary>
    public static Sprite Arte(string nombre)
    {
        string c = Carpeta;
        return c == null ? null : ArteExtra.Uno(c + nombre);
    }

    /// <summary>Cuadros numerados de la temporada actual: Serie("calabaza_", 2).</summary>
    public static Sprite[] Serie(string prefijo, int cantidad)
    {
        string c = Carpeta;
        return c == null ? null : ArteExtra.Serie(c + prefijo, cantidad);
    }

    /// <summary>Copos de nieve (Navidad) u hojas secas (Halloween).</summary>
    public static Sprite[] Particulas { get { return Serie("particula_", 3); } }

    // ------------------------------------------------------------ sonido
    private static string Sufijo { get { return EsNavidad ? "navidad" : "halloween"; } }

    public static string MusicaMenu { get { return Activa ? "temporada_" + Sufijo + "_menu" : null; } }
    public static string MusicaPiso { get { return Activa ? "temporada_" + Sufijo + "_piso" : null; } }
    public static string AmbienteMenu { get { return Activa ? "ambiente_" + Sufijo : null; } }
    /// <summary>Al agarrar un potenciador: cascabeles o un hechizo.</summary>
    public static string SonidoPoder { get { return EsNavidad ? "temporada_navidad_campanas" : (EsHalloween ? "temporada_halloween_hechizo" : null); } }
    /// <summary>Cuando entra el demoledor: "¡JO JO JO!" o una risa fantasmal.</summary>
    public static string SonidoVillano { get { return EsNavidad ? "temporada_navidad_jojo" : (EsHalloween ? "temporada_halloween_risa" : null); } }

    public static void Sonar(string nombre, float volumen = 1f)
    {
        if (!string.IsNullOrEmpty(nombre)) GestorAudio.Reproducir(nombre, volumen);
    }

    // ------------------------------------------------------------ luz y efectos
    /// <summary>Tono de la luz de los pisos: más frío y limpio en Navidad, crepúsculo morado en Halloween.</summary>
    public static Color TenirLuz(Color c, ref float intensidad)
    {
        if (EsNavidad) return Color.Lerp(c, new Color(0.86f, 0.93f, 1f), 0.35f);
        if (EsHalloween)
        {
            intensidad *= 0.86f;
            return Color.Lerp(c, new Color(0.78f, 0.64f, 0.96f), 0.4f);
        }
        return c;
    }

    /// <summary>Al dañar algo: unos copos de nieve o unas hojas que saltan.</summary>
    public static void Chispas(Vector2 punto, int orden)
    {
        Sprite[] s = Particulas;
        if (s == null) return;
        Color color = EsNavidad ? Color.white : new Color(1f, 0.85f, 0.7f);
        for (int i = 0; i < 4; i++)
        {
            Vector2 vel = new Vector2(Random.Range(-1.2f, 1.2f), Random.Range(1.2f, 2.4f));
            ParticulaSimple.Crear(new[] { s[i % s.Length] }, punto + Random.insideUnitCircle * 0.25f, vel, Random.Range(0.6f, 0.9f),
                orden, color, 1.4f, 1f, 3.5f);
        }
    }
}
