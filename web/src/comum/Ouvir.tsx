import { useEffect, useRef, useState } from 'react';
import { Icone } from './Icone';

/** A voz do aparelho, se ele tiver uma — quase todo celular tem. */
function sintese(): SpeechSynthesis | undefined {
  return 'speechSynthesis' in globalThis ? globalThis.speechSynthesis : undefined;
}

/**
 * Lê o texto em voz alta, em português e um pouco mais devagar: para quem
 * não enxerga bem, ou está com as mãos ocupadas no cais. Um toque começa,
 * outro para. Sem voz no aparelho, o botão não aparece — não há o que
 * prometer.
 *
 * Se o texto muda no meio da leitura (a escala saiu, alguém desistiu e a vaga
 * passou para ele), a voz não termina a frase velha: para, avisa que mudou e
 * lê o texto novo.
 */
export function Ouvir({
  texto,
  rotulo = 'Ouvir',
  avisoDeMudanca = 'Atenção: o texto mudou.',
}: {
  readonly texto: string;
  readonly rotulo?: string;
  /** O que a voz diz antes do texto novo, quando ele muda no meio da leitura. */
  readonly avisoDeMudanca?: string;
}) {
  const [falando, definirFalando] = useState(false);
  const minha = useRef<SpeechSynthesisUtterance | null>(null);
  /** O texto que está sendo lido agora, para saber se ele mudou. */
  const lido = useRef<string | null>(null);
  const voz = sintese();

  function falar(voz: SpeechSynthesis, frase: string) {
    voz.cancel();

    const fala = new SpeechSynthesisUtterance(frase);
    fala.lang = 'pt-BR';
    fala.rate = 0.9;
    const portugues = voz.getVoices().find((candidata) => candidata.lang.replace('_', '-') === 'pt-BR');

    if (portugues) {
      fala.voice = portugues;
    }

    // A fala cancelada também termina: só a que está valendo devolve o botão.
    fala.onend = () => {
      if (minha.current === fala) {
        minha.current = null;
        lido.current = null;
        definirFalando(false);
      }
    };
    fala.onerror = fala.onend;
    minha.current = fala;
    lido.current = texto;
    definirFalando(true);
    voz.speak(fala);
  }

  // O texto mudou enquanto a voz lia: para a frase velha e lê a nova.
  useEffect(() => {
    const voz = sintese();

    if (voz && minha.current && lido.current !== texto) {
      falar(voz, `${avisoDeMudanca} ${texto}`);
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps -- só a mudança do texto interessa
  }, [texto]);

  // Saindo da tela, a voz para — se é esta que está falando.
  useEffect(
    () => () => {
      if (minha.current) {
        sintese()?.cancel();
      }
    },
    [],
  );

  if (!voz) {
    return null;
  }

  function alternar(voz: SpeechSynthesis) {
    if (falando) {
      voz.cancel();
      minha.current = null;
      lido.current = null;
      definirFalando(false);

      return;
    }

    falar(voz, texto);
  }

  return (
    <button
      type="button"
      className="secundario"
      onClick={() => {
        alternar(voz);
      }}
    >
      <Icone nome={falando ? 'parar' : 'ouvir'} />
      {falando ? 'Parar de ouvir' : rotulo}
    </button>
  );
}
