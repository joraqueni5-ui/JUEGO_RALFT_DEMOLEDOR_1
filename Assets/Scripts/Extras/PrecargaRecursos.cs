using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Precarga, de a poco y mientras estás en el menú, los sonidos y los dibujos que el juego usa recién a mitad de partida
/// (el primer mini villano, el primer potenciador, el primer efecto, la furia...). Antes se leían del disco y se subían
/// a la GPU en el momento en que aparecían: ese cuadro tardaba más y se sentía un tirón. Ahora ya están en memoria.
/// Reparte el trabajo en varios cuadros (unos pocos archivos por cuadro) para que la precarga misma no trabe el menú.
/// No cambia nada de lo que se ve o se oye.
/// </summary>
public class PrecargaRecursos : MonoBehaviour
{
    private static PrecargaRecursos inst;
    private static readonly List<Object> retenidos = new List<Object>();   // referencias: así no se descargan entre pisos

    /// <summary>True cuando ya terminó.</summary>
    public static bool Lista { get; private set; }

    private static readonly string[] CarpetasSprites =
    {
        "Extras/Mini", "Extras/Poderes", "Extras/Efectos", "Extras/Mejoras", "Extras/Ira", "Extras/Dano", "Extras/Peligros",
        "Extras/Vida", "Extras/Martillos", "Extras/Detalles", "Extras/Carteles", "Extras/Pared", "Extras/Vista", "Extras/Ascensor",
        "Extras/Villanos", "Extras/Temporada",
    };

    /// <summary>Efectos de Resources/SonidosExtra (los ambientes largos se leen en streaming y no hace falta precargarlos).
    /// Si se agrega uno nuevo y no está aquí, se carga como antes la primera vez que suena.</summary>
    private static readonly string[] Sonidos =
    {
        "alarma_aparicion", "apagon", "capa_amenaza_bucle", "casco_roto", "chispazo", "choque_muro",
        "congelado", "desbloqueo", "desinflar", "despertador", "ding", "embestida_carga",
        "embestida_correr", "empujon_demoledor", "golpe_fuerte_jugador", "gota_cae", "grito_multitud", "grito_susto",
        "grunido_cerca", "ira_activar", "ira_bucle", "ira_lista", "ira_onda", "jefe_lanza",
        "jefe_transforma", "laser_robot", "latido", "libros_caen", "logro", "luz_vuelve",
        "mini_golpe", "mini_llamada", "mini_mordida", "mini_vencido", "oleada", "paso_demoledor",
        "pisoton_impacto", "pisoton_salto", "poder_casco", "poder_congelar", "poder_martillo", "poder_turbo",
        "puf_sueno", "rafaga", "red_conectado", "reparado", "resbalon", "ronquido",
        "rugido_demoledor", "temporada_halloween_hechizo", "temporada_halloween_risa", "temporada_navidad_campanas", "temporada_navidad_jojo", "topadora_motor_bucle",
        "torbellino", "voz_hombre_0", "voz_hombre_1", "voz_hombre_2", "voz_hombre_3", "voz_hombre_4",
        "voz_mayor_0", "voz_mayor_1", "voz_mayor_2", "voz_mayor_3", "voz_mayor_4", "voz_mini_0",
        "voz_mini_1", "voz_mini_2", "voz_mini_3", "voz_mini_4", "voz_mujer_0", "voz_mujer_1",
        "voz_mujer_2", "voz_mujer_3", "voz_mujer_4", "voz_villano_0", "voz_villano_1", "voz_villano_2",
        "voz_villano_3", "voz_villano_4",
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Iniciar()
    {
        if (inst != null || Lista) return;
        GameObject g = new GameObject("[PrecargaRecursos]");
        DontDestroyOnLoad(g);
        inst = g.AddComponent<PrecargaRecursos>();
    }

    private IEnumerator Start()
    {
        // Deja que el menú termine de abrir antes de empezar.
        for (int i = 0; i < 30; i++) yield return null;

        // Sonidos extra (efectos cortos que se descomprimen al cargarse): uno por vez y en segundo plano.
        foreach (string nombre in Sonidos)
        {
            ResourceRequest r = Resources.LoadAsync<AudioClip>(SndExtra.Carpeta + nombre);
            while (!r.isDone) yield return null;
            if (r.asset != null) retenidos.Add(r.asset);
        }

        // Dibujos: una carpeta por cuadro.
        foreach (string carpeta in CarpetasSprites)
        {
            Sprite[] s = Resources.LoadAll<Sprite>(carpeta);
            if (s != null) retenidos.AddRange(s);
            yield return null;
        }

        Lista = true;
        Debug.Log("[Precarga] Listo: " + retenidos.Count + " recursos en memoria.");
        Destroy(gameObject);
        inst = null;
    }
}
