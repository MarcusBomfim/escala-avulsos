import { useId, useState } from 'react';
import estilos from './TelaDeEntrada.module.css';

/**
 * O campo da senha, com o botão de mostrar o que se digitou: no celular, com
 * a vista cansada, é melhor conferir a senha que errar cinco vezes e ficar
 * bloqueado.
 */
export function CampoDeSenha({
  rotulo,
  valor,
  aoMudar,
  nova = false,
  descrita,
}: {
  readonly rotulo: string;
  readonly valor: string;
  readonly aoMudar: (valor: string) => void;
  /** Senha que está sendo criada: o gerenciador de senhas do celular oferece guardar. */
  readonly nova?: boolean;
  readonly descrita?: string | undefined;
}) {
  const id = useId();
  const [visivel, definirVisivel] = useState(false);

  return (
    <div className={estilos.campo}>
      <label htmlFor={id}>{rotulo}</label>
      <div className={estilos.senha}>
        <input
          id={id}
          type={visivel ? 'text' : 'password'}
          autoComplete={nova ? 'new-password' : 'current-password'}
          autoCapitalize="none"
          autoCorrect="off"
          spellCheck={false}
          required
          value={valor}
          aria-describedby={descrita}
          onChange={(evento) => {
            aoMudar(evento.target.value);
          }}
        />
        <button
          type="button"
          className="secundario"
          aria-pressed={visivel}
          aria-label={visivel ? `Esconder ${rotulo.toLowerCase()}` : `Mostrar ${rotulo.toLowerCase()}`}
          onClick={() => {
            definirVisivel(!visivel);
          }}
        >
          {visivel ? 'Esconder' : 'Mostrar'}
        </button>
      </div>
    </div>
  );
}
