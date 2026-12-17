import styled from 'styled-components';

export const TriggerBox = styled.div`
  display: flex;
  flex-direction: column;
  gap: 14px;
  background: var(--panel2);
  border: 1px solid var(--line);
  border-radius: var(--radius-sm);
  padding: 14px;
`;

export const DaysRow = styled.div`
  display: flex;
  gap: 6px;
  flex-wrap: wrap;
`;

export const DayButton = styled.button<{ $active: boolean }>`
  background: ${({ $active }) => ($active ? 'var(--accent-bg)' : 'var(--bg2)')};
  color: ${({ $active }) => ($active ? 'var(--accent2)' : 'var(--muted)')};
  border: 1px solid ${({ $active }) => ($active ? 'var(--accent)' : 'var(--line)')};
  border-radius: 20px;
  padding: 3px 12px;
  font-size: 12.5px;
`;

export const TimeRow = styled.div`
  display: flex;
  gap: 8px;
  align-items: center;
`;

export const Occurrence = styled.li`
  display: flex;
  gap: 10px;
  align-items: baseline;
`;

export const OccurrenceList = styled.ol`
  margin: 0;
  padding-left: 20px;
  display: flex;
  flex-direction: column;
  gap: 4px;
`;
