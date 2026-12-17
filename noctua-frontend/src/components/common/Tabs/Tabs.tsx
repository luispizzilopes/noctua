import { List, Tab } from './Tabs.styles';

export interface TabItem {
  id: string;
  label: string;
}

interface TabsProps {
  items: TabItem[];
  active: string;
  onChange: (id: string) => void;
}

export function Tabs({ items, active, onChange }: TabsProps) {
  return (
    <List role="tablist">
      {items.map((item) => (
        <Tab
          key={item.id}
          type="button"
          role="tab"
          aria-selected={item.id === active}
          $active={item.id === active}
          onClick={() => onChange(item.id)}
        >
          {item.label}
        </Tab>
      ))}
    </List>
  );
}
