import { Ring, Wrapper } from './Loading.styles';

export function Loading({ fill = false }: { fill?: boolean }) {
  return (
    <Wrapper $fill={fill} role="status" aria-label="Carregando">
      <Ring />
    </Wrapper>
  );
}
