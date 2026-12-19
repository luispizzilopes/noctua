import { describe, expect, it } from 'vitest';
import { fileManagerName, pathExample } from './pathExample';

describe('pathExample', () => {
  it('usa o formato de cada sistema da instância', () => {
    expect(pathExample('windows')).toBe('C:\\Users\\voce\\projetos\\app');
    expect(pathExample('macos')).toBe('/Users/voce/projetos/app');
    expect(pathExample('linux')).toBe('/home/voce/projetos/app');
  });

  it('mostra um exemplo neutro quando o sistema ainda não chegou ou é desconhecido', () => {
    expect(pathExample(null)).toBe('Caminho completo da pasta');
    expect(pathExample(undefined)).toBe('Caminho completo da pasta');
    expect(pathExample('plan9')).toBe('Caminho completo da pasta');
  });

  it('nomeia o gerenciador de arquivos do sistema', () => {
    expect(fileManagerName('windows')).toBe('Explorer');
    expect(fileManagerName('macos')).toBe('Finder');
    expect(fileManagerName('linux')).toBe('gerenciador de arquivos');
    expect(fileManagerName(null)).toBe('gerenciador de arquivos');
  });
});
