import Constants, { ExecutionEnvironment } from 'expo-constants';
import { activateKeepAwakeAsync, deactivateKeepAwake } from 'expo-keep-awake';
import * as Location from 'expo-location';
import * as TaskManager from 'expo-task-manager';

import { colors } from '@/lib/theme';
import { confirmBackgroundLocation } from './disclosure';
import { recording } from './store';

// GPS'i dinlemenin iki yolu var:
//
// 1) ARKA PLAN (asıl hedef): Ekran kapalıyken, telefon cepteyken bile kayıt sürer.
//    Android bunu bildirim çubuğunda "Patika yürüyüşünü kaydediyor" bildirimiyle yapar.
//    Expo Go'da ÇALIŞMAZ; uygulamanın kendi kurulumunu (development build) gerektirir.
//
// 2) ÖN PLAN (Expo Go'da): Sadece uygulama açıkken kaydeder. Ekran kendiliğinden
//    kapanmasın diye "keep awake" açıyoruz.

export const LOCATION_TASK = 'patika-location-recording';
const KEEP_AWAKE_TAG = 'patika-recording';

export const isExpoGo = Constants.executionEnvironment === ExecutionEnvironment.StoreClient;

export type TrackingMode = 'background' | 'foreground';
export type StartResult = { ok: true; mode: TrackingMode } | { ok: false; reason: string };

const OPTIONS: Location.LocationOptions = {
  accuracy: Location.Accuracy.BestForNavigation,
  timeInterval: 3000, // en sık 3 saniyede bir
  distanceInterval: 5, // en az 5 metre ilerleyince
};

// Arka plan görevi uygulamanın en üst seviyesinde tanımlanmalı: Android uygulamayı
// arka planda "uyandırdığında" ekranlar yüklenmeden bu kod çalışır.
if (!isExpoGo) {
  TaskManager.defineTask<{ locations: Location.LocationObject[] }>(LOCATION_TASK, async ({ data, error }) => {
    if (error) {
      console.warn('Arka plan konum hatası', error.message);
      return;
    }
    if (data?.locations?.length) await recording.addLocations(data.locations);
  });
}

let foregroundSubscription: Location.LocationSubscription | null = null;

async function startForeground() {
  if (foregroundSubscription) return;
  await activateKeepAwakeAsync(KEEP_AWAKE_TAG);
  foregroundSubscription = await Location.watchPositionAsync(OPTIONS, (loc) => {
    void recording.addLocations([loc]);
  });
}

async function startBackground({ askUser }: { askUser: boolean }): Promise<boolean> {
  if (isExpoGo) return false;

  // İzin daha önce verildiyse tekrar sormuyoruz. Verilmediyse önce açıklama (Google Play şartı),
  // kullanıcı kabul ederse sistemin izin ekranı. Kayda devam ederken (uygulama yeniden açıldı) hiç sormuyoruz.
  const current = await Location.getBackgroundPermissionsAsync();
  if (current.status !== 'granted') {
    if (!askUser || !(await confirmBackgroundLocation())) return false;
    const bg = await Location.requestBackgroundPermissionsAsync();
    if (bg.status !== 'granted') return false;
  }

  if (!(await Location.hasStartedLocationUpdatesAsync(LOCATION_TASK))) {
    await Location.startLocationUpdatesAsync(LOCATION_TASK, {
      ...OPTIONS,
      activityType: Location.ActivityType.Fitness,
      pausesUpdatesAutomatically: false,
      showsBackgroundLocationIndicator: true,
      foregroundService: {
        notificationTitle: 'Patika yürüyüşünü kaydediyor 🥾',
        notificationBody: 'Bitirmek için uygulamayı aç ve “Bitir”e dokun.',
        notificationColor: colors.primary,
      },
    });
  }
  return true;
}

/** GPS dinlemeyi başlatır: önce arka plan, olmazsa ön plan. Kaydın durumuna dokunmaz. */
async function startListening({ askUser }: { askUser: boolean }): Promise<StartResult> {
  const fg = await Location.requestForegroundPermissionsAsync();
  if (fg.status !== 'granted') {
    return { ok: false, reason: 'Konum izni olmadan yürüyüş kaydedilemez. Ayarlardan izin verebilirsin.' };
  }

  if (await startBackground({ askUser })) return { ok: true, mode: 'background' };

  await startForeground();
  return { ok: true, mode: 'foreground' };
}

/** "Başlat" */
export async function startTracking(): Promise<StartResult> {
  const result = await startListening({ askUser: true });
  if (result.ok) {
    await recording.start();
    // İlk noktayı beklemeden hemen al, harita boş kalmasın.
    Location.getCurrentPositionAsync({ accuracy: Location.Accuracy.High })
      .then((loc) => recording.addLocations([loc]))
      .catch(() => {});
  }
  return result;
}

/** Uygulama yeniden açıldığında yarım kalmış kayıt varsa dinlemeye devam et. */
export async function resumeTrackingIfNeeded(): Promise<StartResult | null> {
  await recording.ensureLoaded();
  if (recording.getState().status !== 'recording') return null;
  return startListening({ askUser: false });
}

/** "Bitir" */
export async function stopTracking() {
  foregroundSubscription?.remove();
  foregroundSubscription = null;
  void deactivateKeepAwake(KEEP_AWAKE_TAG);

  if (!isExpoGo && (await Location.hasStartedLocationUpdatesAsync(LOCATION_TASK))) {
    await Location.stopLocationUpdatesAsync(LOCATION_TASK);
  }

  await recording.finish();
}
