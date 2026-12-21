import AsyncStorage from '@react-native-async-storage/async-storage';
import { getLocales } from 'expo-localization';
import { useSyncExternalStore } from 'react';
import { AppState } from 'react-native';

import { en } from '@/i18n/en';
import { tr, type Strings } from '@/i18n/tr';

// Uygulamanın dili: Türkçe ya da İngilizce. Metinler src/i18n/tr.ts ve en.ts'de; ekranlar
// `t.map.searching` gibi okur. `t` her okunduğunda o anki dilin metnini verir (temadaki `colors` gibi).
// Ekranlar useLanguage() ile dili dinler; dil değişince yeniden çizilirler.
//
// Varsayılan: telefonun dili Türkçeyse Türkçe, değilse İngilizce. İstenirse Geçmiş ekranından seçilir.

export type Language = 'tr' | 'en';
export type LanguagePreference = 'system' | Language;

const PREFERENCE_KEY = 'patika.language.v1';
const dictionaries: Record<Language, Strings> = { tr, en };

let preference: LanguagePreference = 'system';
let language: Language = resolve();
const listeners = new Set<() => void>();

function systemLanguage(): Language {
  return getLocales()[0]?.languageCode === 'tr' ? 'tr' : 'en';
}

function resolve(): Language {
  return preference === 'system' ? systemLanguage() : preference;
}

function apply() {
  const next = resolve();
  if (next === language) return;
  language = next;
  listeners.forEach((l) => l());
}

/** O anki dilin metinleri: `t.common.retry`, `t.reviews.count(3)`. */
export const t = {} as Strings;
for (const key of Object.keys(tr) as (keyof Strings)[]) {
  Object.defineProperty(t, key, { get: () => dictionaries[language][key], enumerable: true });
}

/** Tarih ve sayı biçimi için: "18 Aralık 2026" / "18 December 2026". */
export function locale() {
  return language === 'tr' ? 'tr-TR' : 'en-GB';
}

void AsyncStorage.getItem(PREFERENCE_KEY).then((saved) => {
  if (saved === 'tr' || saved === 'en' || saved === 'system') {
    preference = saved;
    apply();
  }
});

// Telefonun dili ayarlardan değiştirilip uygulamaya dönülürse.
AppState.addEventListener('change', (state) => {
  if (state === 'active') apply();
});

export const i18n = {
  getLanguage: () => language,
  getPreference: () => preference,
  setPreference(next: LanguagePreference) {
    preference = next;
    void AsyncStorage.setItem(PREFERENCE_KEY, next);
    listeners.forEach((l) => l());
    apply();
  },
  subscribe(listener: () => void) {
    listeners.add(listener);
    return () => {
      listeners.delete(listener);
    };
  },
};

/** Ekranlar bunu çağırır: dil değişince ekran yeniden çizilir ve yeni metinleri okur. */
export function useLanguage(): Language {
  return useSyncExternalStore(i18n.subscribe, i18n.getLanguage);
}

export function useLanguagePreference(): LanguagePreference {
  return useSyncExternalStore(i18n.subscribe, i18n.getPreference);
}
