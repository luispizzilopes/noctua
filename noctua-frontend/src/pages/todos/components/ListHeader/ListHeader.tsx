import { Trash2 } from 'lucide-react';
import { Button, ProgressBar } from '../../../../components/common';
import { Box, Progress, Top } from './ListHeader.styles';

interface ListHeaderProps {
  name: string;
  pending: number;
  done: number;
  onDelete: () => void;
}

export function ListHeader({ name, pending, done, onDelete }: ListHeaderProps) {
  const total = pending + done;
  const percent = total > 0 ? Math.round((done / total) * 100) : 0;

  return (
    <Box>
      <Top>
        <div>
          <h3>{name}</h3>
          <p>
            {total === 0
              ? 'Nenhuma tarefa ainda'
              : pending === 0
                ? `Tudo concluído · ${done} ${done === 1 ? 'tarefa' : 'tarefas'}`
                : `${pending} a fazer · ${done} ${done === 1 ? 'concluída' : 'concluídas'}`}
          </p>
        </div>
        <Button
          variant="danger"
          size="sm"
          aria-label={`Excluir a lista ${name}`}
          onClick={onDelete}
        >
          <Trash2 size={14} />
        </Button>
      </Top>
      {total > 0 && (
        <Progress>
          <ProgressBar value={done} max={total} label={`${done} de ${total} tarefas concluídas`} />
          <span>{percent}%</span>
        </Progress>
      )}
    </Box>
  );
}
