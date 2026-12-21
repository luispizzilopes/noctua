import {
  siAsana,
  siAtlassian,
  siCloudflare,
  siClaude,
  siDiscord,
  siDocker,
  siFigma,
  siGithub,
  siGmail,
  siGooglecalendar,
  siGoogledocs,
  siGoogledrive,
  siGooglemaps,
  siGooglesheets,
  siJira,
  siLinear,
  siMongodb,
  siNotion,
  siPostgresql,
  siPuppeteer,
  siSentry,
  siSqlite,
  siStripe,
  siSupabase,
  siTrello,
  siVercel,
  siZapier,
  type SimpleIcon,
} from 'simple-icons';
import { toBrand } from '../tools/toolIcons';
import type { ToolBrand } from '../tools/toolIcons';

// Palavras do nome da integração → logo. O primeiro que casar vence; conectores sem logo próprio usam o da Claude.
const KEYWORDS: [string, SimpleIcon][] = [
  ['github', siGithub],
  ['drive', siGoogledrive],
  ['calendar', siGooglecalendar],
  ['gmail', siGmail],
  ['sheets', siGooglesheets],
  ['docs', siGoogledocs],
  ['maps', siGooglemaps],
  ['notion', siNotion],
  ['linear', siLinear],
  ['sentry', siSentry],
  ['figma', siFigma],
  ['jira', siJira],
  ['atlassian', siAtlassian],
  ['supabase', siSupabase],
  ['stripe', siStripe],
  ['postgres', siPostgresql],
  ['sqlite', siSqlite],
  ['mongo', siMongodb],
  ['puppeteer', siPuppeteer],
  ['vercel', siVercel],
  ['cloudflare', siCloudflare],
  ['asana', siAsana],
  ['trello', siTrello],
  ['discord', siDiscord],
  ['zapier', siZapier],
  ['docker', siDocker],
];

export function getMcpBrand(name: string, connector: boolean): ToolBrand | null {
  const lower = name.toLowerCase();
  const match = KEYWORDS.find(([keyword]) => lower.includes(keyword));
  if (match) return toBrand(match[1]);
  return connector ? toBrand(siClaude) : null;
}
