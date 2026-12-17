const pad = (value: number) => String(value).padStart(2, '0');

export function formatDuration(ms: number): string {
  if (ms < 1000) return `${Math.round(ms)} ms`;
  const totalSeconds = Math.round(ms / 1000);
  if (totalSeconds < 60) return `${totalSeconds} s`;
  const minutes = Math.floor(totalSeconds / 60);
  const seconds = totalSeconds % 60;
  if (minutes < 60) return seconds ? `${minutes} min ${seconds} s` : `${minutes} min`;
  const hours = Math.floor(minutes / 60);
  const restMinutes = minutes % 60;
  return restMinutes ? `${hours} h ${restMinutes} min` : `${hours} h`;
}

export function formatTokens(tokens: number): string {
  if (tokens < 1000) return String(tokens);
  if (tokens < 1_000_000)
    return `${(tokens / 1000).toFixed(tokens < 10_000 ? 1 : 0)} mil`.replace('.', ',');
  return `${(tokens / 1_000_000).toFixed(1)} mi`.replace('.', ',');
}

export function formatCost(costUsd: number | null): string {
  if (costUsd === null) return '—';
  return costUsd.toLocaleString('pt-BR', { style: 'currency', currency: 'USD' });
}

function startOfDay(date: Date): number {
  return new Date(date.getFullYear(), date.getMonth(), date.getDate()).getTime();
}

const time = (date: Date) => `${pad(date.getHours())}:${pad(date.getMinutes())}`;

// Datas relativas: "hoje às 14:05", "amanhã às 01:00", "ontem às 22:10" ou "12/03 às 09:00".
export function formatDateTime(
  value: string | Date | null | undefined,
  now: Date = new Date(),
): string {
  if (!value) return '—';
  const date = typeof value === 'string' ? new Date(value) : value;
  if (Number.isNaN(date.getTime())) return '—';
  const dayDiff = Math.round((startOfDay(date) - startOfDay(now)) / 86_400_000);
  if (dayDiff === 0) return `hoje às ${time(date)}`;
  if (dayDiff === 1) return `amanhã às ${time(date)}`;
  if (dayDiff === -1) return `ontem às ${time(date)}`;
  const day = `${pad(date.getDate())}/${pad(date.getMonth() + 1)}`;
  const year = date.getFullYear() !== now.getFullYear() ? `/${date.getFullYear()}` : '';
  return `${day}${year} às ${time(date)}`;
}

// "há 5 min", "há 2 h", "há 3 dias"; para o futuro, "em 5 min".
export function formatRelative(
  value: string | Date | null | undefined,
  now: Date = new Date(),
): string {
  if (!value) return '—';
  const date = typeof value === 'string' ? new Date(value) : value;
  const diffMs = date.getTime() - now.getTime();
  const abs = Math.abs(diffMs);
  const minutes = Math.round(abs / 60_000);
  let text: string;
  if (minutes < 1) return 'agora';
  if (minutes < 60) text = `${minutes} min`;
  else if (minutes < 60 * 24) text = `${Math.round(minutes / 60)} h`;
  else {
    const days = Math.round(minutes / (60 * 24));
    text = `${days} ${days === 1 ? 'dia' : 'dias'}`;
  }
  return diffMs < 0 ? `há ${text}` : `em ${text}`;
}

const WEEKDAYS = ['dom', 'seg', 'ter', 'qua', 'qui', 'sex', 'sáb'];

// Quando uma janela de uso reinicia: "em 3 h 10 min" se for nas próximas 24 h; senão "sex 09:00".
export function formatReset(
  value: string | Date | null | undefined,
  now: Date = new Date(),
): string {
  if (!value) return '—';
  const date = typeof value === 'string' ? new Date(value) : value;
  if (Number.isNaN(date.getTime())) return '—';
  const diffMs = date.getTime() - now.getTime();
  if (diffMs <= 0) return 'agora';
  if (diffMs < 24 * 3_600_000) {
    const totalMinutes = Math.max(1, Math.round(diffMs / 60_000));
    const hours = Math.floor(totalMinutes / 60);
    const minutes = totalMinutes % 60;
    if (hours === 0) return `em ${minutes} min`;
    return minutes ? `em ${hours} h ${minutes} min` : `em ${hours} h`;
  }
  return `${WEEKDAYS[date.getDay()]} ${time(date)}`;
}
