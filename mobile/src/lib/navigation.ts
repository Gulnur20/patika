import { router } from 'expo-router';

/**
 * Keşfet haritasına git ve bu rotayı seç. "at" sayesinde aynı rotaya
 * ikinci kez gelindiğinde de harita rotayı yeniden gösterir.
 */
/** Bir kullanıcının herkese açık profili (rota sahibi, yorum ya da fotoğraf yazarı). */
export function openProfile(userName: string) {
  router.push({ pathname: '/user', params: { name: userName } });
}

export function showTrailOnMap(trailId: string) {
  router.navigate({ pathname: '/', params: { trailId, at: String(Date.now()) } });
}
