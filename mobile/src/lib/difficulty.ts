import type { Difficulty } from './api';

export const DIFFICULTIES: Difficulty[] = ['Easy', 'Moderate', 'Hard'];

export const difficultyLabel: Record<Difficulty, string> = {
  Easy: 'Kolay',
  Moderate: 'Orta',
  Hard: 'Zor',
};

export const difficultyColor: Record<Difficulty, string> = {
  Easy: '#2E7D32',
  Moderate: '#EF6C00',
  Hard: '#C62828',
};
