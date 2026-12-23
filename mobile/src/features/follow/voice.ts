import AsyncStorage from '@react-native-async-storage/async-storage';
import * as Speech from 'expo-speech';
import { useSyncExternalStore } from 'react';

import { i18n } from '@/lib/i18n';

// Rota takibinde sesli uyarılar ("Rotadan çıktın, rota kuzeyde 60 metre uzakta"). Telefon cepteyken
// titreşim kaçabilir; ses duyulur. Açık/kapalı tercihi telefonda saklanır, varsayılan açık.

const KEY = 'patika.followVoice.v1';

let enabled = true;
const listeners = new Set<() => void>();

void AsyncStorage.getItem(KEY).then((saved) => {
  if (saved === 'off') {
    enabled = false;
    listeners.forEach((l) => l());
  }
});

export const followVoice = {
  isOn: () => enabled,
  set(next: boolean) {
    enabled = next;
    if (!next) void Speech.stop();
    void AsyncStorage.setItem(KEY, next ? 'on' : 'off');
    listeners.forEach((l) => l());
  },
  subscribe(listener: () => void) {
    listeners.add(listener);
    return () => {
      listeners.delete(listener);
    };
  },
  /** Kapalıysa bir şey yapmaz. Önceki cümle bitmediyse keser: en güncel bilgi duyulsun. */
  say(text: string) {
    if (!enabled) return;
    void Speech.stop();
    Speech.speak(text, { language: i18n.getLanguage() === 'tr' ? 'tr-TR' : 'en-US', rate: 0.95 });
  },
  stop: () => void Speech.stop(),
};

export function useFollowVoice() {
  return useSyncExternalStore(followVoice.subscribe, followVoice.isOn);
}
