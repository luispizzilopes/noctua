import { describe, expect, it } from 'vitest';
import {
  effectiveFields,
  exampleResult,
  findMentions,
  guessFieldType,
  mentionedNames,
  segments,
  unknownMentions,
  withNewField,
} from './fieldMentions';
import { ancestorsOf } from './flowGraph';

describe('findMentions', () => {
  it('acha menções a campos pelo nome', () => {
    const text = 'Devolva @total_correcoes e @resumo_bugs, depois @relatorio.';

    expect(findMentions(text).map((m) => m.name)).toEqual([
      'total_correcoes',
      'resumo_bugs',
      'relatorio',
    ]);
    expect(findMentions(text)[0]).toEqual({ name: 'total_correcoes', start: 8, end: 24 });
  });

  it('ignora e-mails, pacotes, decoradores em maiúsculas e arrobas soltas', () => {
    const text =
      'Fale com ana@exemplo.com, instale @types/node e @angular/core, use @Injectable e um @ solto, e @a-b.';

    expect(findMentions(text)).toEqual([]);
  });

  it('conta o campo no fim da frase e entre parênteses', () => {
    expect(mentionedNames('Veja (@plano). Depois @plano e @fontes')).toEqual(['plano', 'fontes']);
  });
});

describe('unknownMentions', () => {
  it('devolve só o que foi citado e não existe no retorno', () => {
    const fields = [{ name: 'relatorio', type: 'Text' as const }];

    expect(unknownMentions('@relatorio e @total e @total', fields)).toEqual(['total']);
  });
});

describe('segments', () => {
  const fields = [{ name: 'relatorio', type: 'Text' as const }];

  it('mantém o texto inteiro, sem perder nem repetir nenhuma letra', () => {
    const text = 'Leia {etapas.coleta.itens} e devolva @relatorio, @novo e {cliente}.\nFim';

    expect(
      segments(text, fields)
        .map((s) => s.text)
        .join(''),
    ).toBe(text);
  });

  it('classifica campos conhecidos, desconhecidos e referências', () => {
    const result = segments('a @relatorio b @novo c {cliente}', fields).filter(
      (s) => s.kind !== 'text',
    );

    expect(result).toEqual([
      { text: '@relatorio', kind: 'field' },
      { text: '@novo', kind: 'unknown' },
      { text: '{cliente}', kind: 'reference' },
    ]);
  });
});

describe('guessFieldType', () => {
  it.each([
    ['total_correcoes', 'Number'],
    ['quantidade', 'Number'],
    ['tem_erros', 'Boolean'],
    ['itens', 'TextList'],
    ['arquivos_alterados', 'TextList'],
    ['relatorio_final', 'Text'],
    ['relatorio', 'Text'],
  ])('%s → %s', (name, type) => expect(guessFieldType(name)).toBe(type));
});

describe('campos do retorno', () => {
  it('sem campos próprios vale o padrão do tipo de ação', () => {
    expect(
      effectiveFields({ actionType: 'WebResearch', returnFields: null }).map((f) => f.name),
    ).toEqual(['itens', 'fontes']);
    expect(
      effectiveFields({ actionType: 'Free', returnFields: [{ name: 'x', type: 'Text' }] }),
    ).toHaveLength(1);
  });

  it('criar o primeiro campo próprio parte do padrão do tipo e não repete nome', () => {
    const created = withNewField({ actionType: 'Planning', returnFields: null }, 'total_pontos');

    expect(created.map((f) => f.name)).toEqual(['plano', 'total_pontos']);
    expect(created[1].type).toBe('Number');
    expect(withNewField({ actionType: 'Planning', returnFields: created }, 'plano')).toBe(created);
  });

  it('o exemplo de retorno traz cada campo com um valor do tipo certo', () => {
    const example = JSON.parse(
      exampleResult([
        { name: 'total_correcoes', type: 'Number' },
        { name: 'resumo_bugs', type: 'Text' },
        { name: 'tem_erros', type: 'Boolean' },
        { name: '', type: 'Text' },
      ]),
    );

    expect(example.campos).toEqual({ total_correcoes: 0, resumo_bugs: 'texto', tem_erros: true });
    expect(example.status).toBe('sucesso');
  });
});

describe('ancestorsOf', () => {
  const step = (key: string, to: string[] = []) => ({
    key,
    name: key,
    instruction: '',
    actionType: 'Free' as const,
    links: to.map((t) => ({ to: t })),
  });

  it('lista só as etapas que vêm antes, em qualquer caminho', () => {
    const steps = [
      step('a', ['b', 'c']),
      step('b', ['d']),
      step('c', ['d']),
      step('d'),
      step('solta'),
    ];

    expect(ancestorsOf(steps, 'd').map((s) => s.key)).toEqual(['a', 'b', 'c']);
    expect(ancestorsOf(steps, 'a')).toEqual([]);
    expect(ancestorsOf(steps, 'solta')).toEqual([]);
  });

  it('não trava com laço (fluxo inválido)', () => {
    const steps = [step('a', ['b']), step('b', ['a'])];

    expect(ancestorsOf(steps, 'a').map((s) => s.key)).toEqual(['b']);
  });
});
