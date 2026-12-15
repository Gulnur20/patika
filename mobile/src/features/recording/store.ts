import AsyncStorage from '@react-native-async-storage/async-storage';
import type { LocationObject } from 'expo-location';
import { useSyncExternalStore } from 'react';

import { distanceMeters } from './metrics';
import type { RecordingState, TrackPoint } from './types';

// Kaydın tek "doğru kaynağı". React bileşenleri de, arka plan görevi de buraya yazar/okur.
// Her değişiklik telefona da kaydedilir: uygulama kapanırsa/çökerse yürüyüş kaybolmaz.

const STORAGE_KEY = 'patika.recording.v1';

/** Bundan kötü doğruluktaki noktalar (ör. binanın içindeyken) rotayı zikzak yapar, atıyoruz. */
const MAX_ACCURACY_M = 30;

/** Dururken GPS noktası yerinde "titrer"; bundan kısa hareketleri yeni nokta saymıyoruz. */
const MIN_STEP_M = 2;

const EMPTY: RecordingState = { status: 'idle', startedAt: null, finishedAt: null, points: [] };

let state: RecordingState = EMPTY;
let loaded: Promise<void> | null = null;
const listeners = new Set<() => void>();

function set(next: RecordingState) {
  state = next;
  listeners.forEach((l) => l());
  AsyncStorage.setItem(STORAGE_KEY, JSON.stringify(next)).catch((e) => console.warn('Kayıt saklanamadı', e));
}

/** Telefona kaydedilmiş yarım bir yürüyüş varsa belleğe yükler (bir kez). */
function ensureLoaded() {
  loaded ??= AsyncStorage.getItem(STORAGE_KEY)
    .then((raw) => {
      if (raw) {
        state = JSON.parse(raw) as RecordingState;
        listeners.forEach((l) => l());
      }
    })
    .catch((e) => console.warn('Kayıt okunamadı', e));
  return loaded;
}

function toTrackPoint(l: LocationObject): TrackPoint {
  return {
    latitude: l.coords.latitude,
    longitude: l.coords.longitude,
    elevation: l.coords.altitude ?? null,
    time: new Date(l.timestamp).toISOString(),
    accuracy: l.coords.accuracy ?? null,
  };
}

export const recording = {
  ensureLoaded,

  getState: () => state,

  subscribe(listener: () => void) {
    listeners.add(listener);
    return () => listeners.delete(listener);
  },

  async start() {
    await ensureLoaded();
    set({ status: 'recording', startedAt: new Date().toISOString(), finishedAt: null, points: [] });
  },

  /** GPS'ten gelen konumları süzgeçten geçirip ekler. */
  async addLocations(locations: LocationObject[]) {
    await ensureLoaded();
    if (state.status !== 'recording') return;

    const points = [...state.points];
    for (const loc of locations) {
      const p = toTrackPoint(loc);
      if (p.accuracy !== null && p.accuracy > MAX_ACCURACY_M) continue;

      const last = points[points.length - 1];
      if (last) {
        if (Date.parse(p.time) <= Date.parse(last.time)) continue; // aynı/eskimiş nokta
        if (distanceMeters(last, p) < MIN_STEP_M) continue; // yerinde titreme
      }
      points.push(p);
    }

    if (points.length !== state.points.length) set({ ...state, points });
  },

  async finish() {
    await ensureLoaded();
    if (state.status !== 'recording') return;
    set({ ...state, status: 'finished', finishedAt: new Date().toISOString() });
  },

  async discard() {
    await ensureLoaded();
    set(EMPTY);
  },
};

/** React bileşenlerinde: const rec = useRecording(); */
export function useRecording() {
  return useSyncExternalStore(recording.subscribe, recording.getState);
}
