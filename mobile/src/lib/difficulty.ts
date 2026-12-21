import type { Difficulty } from './api';
import { t } from './i18n';
import { theme } from './theme';

export const DIFFICULTIES: Difficulty[] = ['Easy', 'Moderate', 'Hard'];

/** Zorluk adı, o anki dilde. */
export const difficultyLabel = {} as Record<Difficulty, string>;
for (const d of DIFFICULTIES) {
  Object.defineProperty(difficultyLabel, d, { get: () => t.difficulty[d], enumerable: true });
}

const light: Record<Difficulty, string> = { Easy: '#2E7D32', Moderate: '#EF6C00', Hard: '#C62828' };
const dark: Record<Difficulty, string> = { Easy: '#66BB6A', Moderate: '#FFA726', Hard: '#EF5350' };

/** Zorluk rengi; koyu temada koyu zeminde okunsun diye daha açık tonlar. */
export const difficultyColor = {} as Record<Difficulty, string>;
for (const d of DIFFICULTIES) {
  Object.defineProperty(difficultyColor, d, { get: () => (theme.getScheme() === 'dark' ? dark : light)[d], enumerable: true });
}
