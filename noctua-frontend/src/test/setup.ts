import { cleanup } from '@testing-library/react';
import { afterEach } from 'vitest';

// jsdom não implementa scrollIntoView (usado pelo dropdown para manter a opção ativa à vista).
Element.prototype.scrollIntoView = () => {};
// E o scrollTo de elementos (usado para rolar o chat do assistente até a última mensagem).
Element.prototype.scrollTo = () => {};

afterEach(() => cleanup());
