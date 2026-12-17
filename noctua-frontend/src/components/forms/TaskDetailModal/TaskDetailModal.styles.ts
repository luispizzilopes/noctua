import styled from 'styled-components';

export const ArtifactRow = styled.div`
  display: grid;
  grid-template-columns: 130px 1fr 1.4fr auto;
  gap: 8px;
  align-items: start;

  @media (max-width: 700px) {
    grid-template-columns: 1fr;
  }
`;

export const Section = styled.div`
  display: flex;
  flex-direction: column;
  gap: 10px;
  padding-top: 14px;
  border-top: 1px solid var(--line);
`;
