import { router } from 'expo-router';

/**
 * Keşfet haritasına git ve bu rotayı seç. "at" sayesinde aynı rotaya
 * ikinci kez gelindiğinde de harita rotayı yeniden gösterir.
 */
export function showTrailOnMap(trailId: string) {
  router.navigate({ pathname: '/', params: { trailId, at: String(Date.now()) } });
}
