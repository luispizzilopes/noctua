import { User } from 'lucide-react';
import { Button, OwlMark } from '../../../../components/common';
import type { ChatMessage } from '../../../../hooks/useAssistantChat';
import { ProposalStatus } from '../ProposalStatus/ProposalStatus';
import { Avatar, Bubble, Dots, List, Row, Suggestions, Thinking } from './MessageList.styles';

interface MessageListProps {
  messages: ChatMessage[];
  sending: boolean;
  disabled: boolean;
  onSuggestion: (text: string) => void;
  /** A sugestão já escolhida, quando a conversa só segue depois de preencher mais coisas. */
  selectedSuggestion?: string | null;
}

export function MessageList({
  messages,
  sending,
  disabled,
  onSuggestion,
  selectedSuggestion = null,
}: MessageListProps) {
  const lastId = messages[messages.length - 1]?.id;

  return (
    <List aria-live="polite">
      {messages.map((message) => {
        const user = message.role === 'user';
        const suggestions =
          !user && message.id === lastId && !sending ? (message.reply?.suggestions ?? []) : [];
        return (
          <Row key={message.id}>
            <Avatar>{user ? <User size={18} aria-label="Você" /> : <OwlMark size={20} />}</Avatar>
            <div>
              <Bubble $user={user}>{message.text}</Bubble>
              {!user && message.reply?.proposal && message.proposalState !== 'Pending' && (
                <ProposalStatus message={message} />
              )}
              {suggestions.length > 0 && (
                <Suggestions>
                  {suggestions.map((suggestion) => (
                    <Button
                      key={suggestion}
                      size="sm"
                      variant={suggestion === selectedSuggestion ? 'primary' : 'ghost'}
                      aria-pressed={suggestion === selectedSuggestion}
                      disabled={disabled}
                      onClick={() => onSuggestion(suggestion)}
                    >
                      {suggestion}
                    </Button>
                  ))}
                </Suggestions>
              )}
            </div>
          </Row>
        );
      })}
      {sending && (
        <Row>
          <Avatar>
            <OwlMark size={20} />
          </Avatar>
          <Thinking role="status">
            Claude está pensando
            <Dots aria-hidden="true">
              <i />
              <i />
              <i />
            </Dots>
          </Thinking>
        </Row>
      )}
    </List>
  );
}
