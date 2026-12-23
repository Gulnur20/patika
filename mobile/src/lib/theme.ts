import AsyncStorage from '@react-native-async-storage/async-storage';
import * as SystemUI from 'expo-system-ui';
import { Appearance, Platform } from 'react-native';
import { useSyncExternalStore } from 'react';

// Uygulamanın renkleri tek yerde: açık ve koyu tema, üstüne seçilebilen vurgu rengi (yeşil, mavi, turuncu, mor).
// Değiştirmek istersen sadece burayı düzenle.
//
// Nasıl çalışıyor? Ekranlar `colors.text` gibi okuyor; `colors` her okunduğunda o anki temanın
// rengini verir. Stiller `themed(() => StyleSheet.create({...}))` ile tanımlanıyor: her tema için
// bir kez hesaplanıp saklanır. Ekranlar useThemeScheme() ile temayı dinler; tema değişince yeniden
// çizilirler ve yeni renkler okunur. Böylece uygulama yeniden başlamaz, açık ekran kaybolmaz.

export type Scheme = 'light' | 'dark';
export type ThemePreference = 'system' | Scheme;

const light = {
  primary: '#2E7D32', // orman yeşili: düğme zemini (üstünde beyaz yazı)
  primaryDark: '#1B5E20', // yeşil yazı ve vurgular (koyu temada açık yeşil olur)
  onPrimary: '#FFFFFF', // yeşil düğme üstündeki yazı
  background: '#F7F7F2',
  card: '#FFFFFF',
  text: '#1F2A1F',
  muted: '#6B776B',
  border: '#E2E6DF',
  warning: '#B26A00',
  danger: '#C62828',
  warningBackground: '#FFF3E0', // hata/uyarı kutusu
  successBackground: '#E8F5E9',
  dangerBackground: '#FDECEA',
  mapLabelBackground: 'rgba(255,255,255,0.8)', // harita üstündeki kaynak yazısı
};

export type Palette = typeof light;

const dark: Palette = {
  primary: '#388E3C', // beyaz yazı okunsun diye çok açılmadı
  primaryDark: '#81C784',
  onPrimary: '#FFFFFF',
  background: '#121512',
  card: '#1E241E',
  text: '#E6EBE5',
  muted: '#9AA59A',
  border: '#2F382F',
  warning: '#FFB74D',
  danger: '#EF5350',
  warningBackground: '#3A2A12',
  successBackground: '#1B3320',
  dangerBackground: '#3B1D1D',
  mapLabelBackground: 'rgba(30,36,30,0.85)',
};

/**
 * Vurgu renkleri: düğmeler, seçili sekmeler, bağlantılar. Her biri açık ve koyu tema için ayrı:
 * primary üstünde beyaz yazı okunmalı (kontrast ≥ 4.5), primaryDark ise zemin üstünde yazı rengi
 * (açık temada koyu ton, koyu temada açık ton).
 */
export type Accent = 'forest' | 'sea' | 'sunset' | 'lavender';
export const ACCENTS: Accent[] = ['forest', 'sea', 'sunset', 'lavender'];

const accents: Record<Accent, Record<Scheme, Pick<Palette, 'primary' | 'primaryDark'>>> = {
  forest: { light: { primary: '#2E7D32', primaryDark: '#1B5E20' }, dark: { primary: '#388E3C', primaryDark: '#81C784' } },
  sea: { light: { primary: '#1565C0', primaryDark: '#0D47A1' }, dark: { primary: '#1976D2', primaryDark: '#90CAF9' } },
  sunset: { light: { primary: '#BF360C', primaryDark: '#8D2A0A' }, dark: { primary: '#BF360C', primaryDark: '#FFAB91' } },
  lavender: { light: { primary: '#6A1B9A', primaryDark: '#4A148C' }, dark: { primary: '#7B1FA2', primaryDark: '#CE93D8' } },
};

/** Ayarlardaki renk dairesi: açık temadaki ana renk. */
export function accentSwatch(accent: Accent): string {
  return accents[accent].light.primary;
}

/** Paylaşım kartının zemini: vurgu renginin açık ve koyu tonu (üstünde beyaz yazı okunur). */
export function accentGradient(accent: Accent): [string, string] {
  return [accents[accent].light.primary, accents[accent].light.primaryDark];
}

/**
 * Harita üstündeki rota çizgisi: harita kareleri (OpenTopoMap) her iki temada da açık renkli, bu yüzden
 * çizgi temayla değişmez, hep koyu yeşil.
 */
/**
 * Kart gölgesi, 1 (hafif) … 6 (havada duran kart). Android `elevation` kullanır; iOS onu tanımaz,
 * orada aynı derinlik shadow* ayarlarıyla verilir. Stillerde: `{ ...shadow(4) }`.
 */
export function shadow(level: number) {
  return Platform.OS === 'ios'
    ? {
        shadowColor: '#000',
        shadowOpacity: 0.1 + level * 0.015,
        shadowRadius: 1 + level * 1.5,
        shadowOffset: { width: 0, height: Math.ceil(level / 2) },
      }
    : { elevation: level };
}

export const ROUTE_COLOR = '#1B5E20';

/**
 * Isı haritası çizgisi: yarı saydam turuncu-kırmızı. Aynı yoldaki çizgiler üst üste bindikçe renk
 * koyulaşır; tek yürüyüş açık, sık yürünen yol neredeyse opak görünür. Harita açık renkli olduğu için temayla değişmez.
 */
export const HEAT_COLOR = 'rgba(230, 74, 25, 0.4)';

const PREFERENCE_KEY = 'patika.theme.v1';
const ACCENT_KEY = 'patika.accent.v1';
let preference: ThemePreference = 'system';
let accent: Accent = 'forest';
let scheme: Scheme = resolve();
const listeners = new Set<() => void>();

function resolve(): Scheme {
  if (preference !== 'system') return preference;
  return Appearance.getColorScheme() === 'dark' ? 'dark' : 'light';
}

function apply() {
  const next = resolve();
  if (next === scheme) return;
  scheme = next;
  key = `${scheme}:${accent}`;
  listeners.forEach((l) => l());
  void SystemUI.setBackgroundColorAsync(palettes[scheme].background);
}

const palettes: Record<Scheme, Palette> = { light, dark };

/** Tema + vurgu rengi: stiller bu anahtarla saklanır, ekranlar bu değişince yeniden çizilir. */
let key = `${scheme}:${accent}`;

/** O anki temanın renkleri. Her okumada güncel tema: `colors.text`. */
export const colors = {} as Palette;
for (const name of Object.keys(light) as (keyof Palette)[]) {
  const fromAccent = name === 'primary' || name === 'primaryDark';
  Object.defineProperty(colors, name, {
    get: () => (fromAccent ? accents[accent][scheme][name] : palettes[scheme][name]),
    enumerable: true,
  });
}

/**
 * Temaya göre değişen stiller: `const styles = themed(() => StyleSheet.create({ ... }))`.
 * İçeride `colors` kullanılır; her tema için bir kez hesaplanır.
 */
export function themed<T extends object>(factory: () => T): T {
  const cache: Record<string, T> = {};
  const current = () => (cache[key] ??= factory());
  return new Proxy({} as T, {
    get: (_, key) => current()[key as keyof T],
    has: (_, key) => key in current(),
    ownKeys: () => Reflect.ownKeys(current()),
    getOwnPropertyDescriptor: (_, key) => Object.getOwnPropertyDescriptor(current(), key),
  });
}

Appearance.addChangeListener(apply); // sistem teması değişti (ör. telefon akşam koyuya geçti)

// Kayıtlı seçimi oku. İlk çizim sistem temasıyla olur; seçim farklıysa hemen değişir.
void AsyncStorage.multiGet([PREFERENCE_KEY, ACCENT_KEY]).then(([[, saved], [, savedAccent]]) => {
  if (savedAccent && (ACCENTS as string[]).includes(savedAccent)) setAccent(savedAccent as Accent, false);
  if (saved === 'light' || saved === 'dark' || saved === 'system') {
    preference = saved;
    apply();
  }
});

function setAccent(next: Accent, save: boolean) {
  if (save) void AsyncStorage.setItem(ACCENT_KEY, next);
  if (next === accent) return;
  accent = next;
  key = `${scheme}:${accent}`;
  listeners.forEach((l) => l());
}
void SystemUI.setBackgroundColorAsync(palettes[scheme].background);

export const theme = {
  getScheme: () => scheme,
  getPreference: () => preference,
  getAccent: () => accent,
  getKey: () => key,
  setAccent: (next: Accent) => setAccent(next, true),
  setPreference(next: ThemePreference) {
    preference = next;
    void AsyncStorage.setItem(PREFERENCE_KEY, next);
    listeners.forEach((l) => l()); // seçim düğmeleri de güncellensin
    apply();
  },
  subscribe(listener: () => void) {
    listeners.add(listener);
    return () => {
      listeners.delete(listener);
    };
  },
};

/** Ekranlar bunu çağırır: tema değişince ekran yeniden çizilir ve yeni renkleri okur. */
export function useThemeScheme(): Scheme {
  useSyncExternalStore(theme.subscribe, theme.getKey); // vurgu rengi değişince de yeniden çiz
  return scheme;
}

export function useAccent(): Accent {
  return useSyncExternalStore(theme.subscribe, theme.getAccent);
}

export function useThemePreference(): ThemePreference {
  return useSyncExternalStore(theme.subscribe, theme.getPreference);
}

