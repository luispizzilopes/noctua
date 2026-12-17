import type { EmailFormat, EmailSecurity, EmailSendOn } from '../services/email/emailService';

export const emailSecurityOptions: { value: EmailSecurity; label: string; port: number }[] = [
  { value: 'StartTls', label: 'STARTTLS (porta 587)', port: 587 },
  { value: 'SslOnConnect', label: 'SSL/TLS (porta 465)', port: 465 },
  { value: 'None', label: 'Sem criptografia (porta 25)', port: 25 },
];

export const emailFormatOptions: { value: EmailFormat; label: string }[] = [
  { value: 'PlainText', label: 'Texto simples' },
  { value: 'Html', label: 'HTML' },
];

export const emailSendOnOptions: { value: EmailSendOn; label: string }[] = [
  { value: 'Always', label: 'Sempre que a execução terminar' },
  { value: 'OnSuccess', label: 'Só quando concluir com sucesso' },
  { value: 'OnFailure', label: 'Só quando falhar' },
];

// Marcadores aceitos nos modelos e nas mensagens simples (o que não existe fica como está).
export const emailPlaceholders: { token: string; description: string }[] = [
  { token: '{automacao}', description: 'Nome da automação' },
  { token: '{execucao.estado}', description: 'Concluída, Falhou…' },
  { token: '{execucao.resumo}', description: 'O que cada etapa fez' },
  { token: '{execucao.motivo}', description: 'Motivo do estado final' },
  { token: '{execucao.data}', description: 'Data do término' },
  { token: '{execucao.hora}', description: 'Hora do término' },
  { token: '{execucao.duracao}', description: 'Quanto durou' },
  { token: '{etapas.chave}', description: 'Resumo de uma etapa' },
  { token: '{etapas.chave.campo}', description: 'Campo retornado por uma etapa' },
  { token: '{variaveis.nome}', description: 'Variável da automação' },
];
