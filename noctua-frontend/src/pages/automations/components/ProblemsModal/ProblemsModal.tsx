import { Button, Modal } from '../../../../components/common';
import { Problems } from './ProblemsModal.styles';

interface ProblemsModalProps {
  title: string;
  intro: string;
  problems: string[];
  onClose: () => void;
}

// Lista o que a API devolveu quando uma ação é recusada (ex.: o que falta para ativar, RN-A05).
export function ProblemsModal({ title, intro, problems, onClose }: ProblemsModalProps) {
  return (
    <Modal
      title={title}
      onClose={onClose}
      actions={
        <Button variant="primary" onClick={onClose}>
          Entendi
        </Button>
      }
    >
      <p>{intro}</p>
      <Problems>
        {problems.map((problem, index) => (
          <li key={index}>{problem}</li>
        ))}
      </Problems>
    </Modal>
  );
}
