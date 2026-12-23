import { useEffect, useState } from 'react';
import { Server, SlidersHorizontal, Sparkles, Tags, Webhook, type LucideIcon } from 'lucide-react';
import { PageHeader, Stack } from '../../components/common';
import { ClaudeAccessCard } from './components/ClaudeAccessCard/ClaudeAccessCard';
import { CallbackCard } from './components/CallbackCard/CallbackCard';
import { HttpHostsCard } from './components/HttpHostsCard/HttpHostsCard';
import { InstanceCard } from './components/InstanceCard/InstanceCard';
import { LimitsCard } from './components/LimitsCard/LimitsCard';
import { TagsCard } from './components/TagsCard/TagsCard';
import { Content, Layout, NavButton, SectionNav } from './SettingsPage.styles';

interface SettingsSection {
  id: string;
  label: string;
  hint: string;
  icon: LucideIcon;
}

const SECTIONS: SettingsSection[] = [
  { id: 'claude', label: 'Acesso ao Claude', hint: 'Instalação e modelo', icon: Sparkles },
  { id: 'limits', label: 'Limites', hint: 'Execuções e preferências', icon: SlidersHorizontal },
  { id: 'tags', label: 'Etiquetas', hint: 'Cores, nomes e mesclagem', icon: Tags },
  { id: 'http', label: 'Etapas HTTP', hint: 'Destinos permitidos', icon: Webhook },
  { id: 'instance', label: 'Instância', hint: 'Versão e token de acesso', icon: Server },
];

export function SettingsPage() {
  const [active, setActive] = useState(SECTIONS[0].id);

  // Destaca no menu a seção que está na parte de cima da tela.
  useEffect(() => {
    if (typeof IntersectionObserver === 'undefined') return;
    const observer = new IntersectionObserver(
      (entries) => {
        const visible = entries.find((entry) => entry.isIntersecting);
        if (visible) setActive(visible.target.id);
      },
      { rootMargin: '-10% 0px -70% 0px' },
    );
    for (const section of SECTIONS) {
      const element = document.getElementById(section.id);
      if (element) observer.observe(element);
    }
    return () => observer.disconnect();
  }, []);

  function go(id: string) {
    setActive(id);
    document.getElementById(id)?.scrollIntoView({ behavior: 'smooth', block: 'start' });
  }

  return (
    <Content>
      <PageHeader title="Configurações" subtitle="Acesso ao Claude e limites da instância" />
      <Layout>
        <SectionNav aria-label="Seções das configurações">
          {SECTIONS.map(({ id, label, hint, icon: Icon }) => (
            <NavButton
              key={id}
              type="button"
              $active={active === id}
              aria-current={active === id ? 'true' : undefined}
              onClick={() => go(id)}
            >
              <Icon size={16} aria-hidden />
              <span>
                {label}
                <small>{hint}</small>
              </span>
            </NavButton>
          ))}
        </SectionNav>
        <Stack $gap={24}>
          <section id="claude">
            <ClaudeAccessCard />
          </section>
          <section id="limits">
            <LimitsCard />
          </section>
          <section id="tags">
            <TagsCard />
          </section>
          <section id="http">
            <Stack $gap={24}>
              <HttpHostsCard />
              <CallbackCard />
            </Stack>
          </section>
          <section id="instance">
            <InstanceCard />
          </section>
        </Stack>
      </Layout>
    </Content>
  );
}
