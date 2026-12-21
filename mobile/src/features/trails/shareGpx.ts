import { File, Paths } from 'expo-file-system';
import * as Sharing from 'expo-sharing';

import { api } from '@/lib/api';
import { t } from '@/lib/i18n';

/**
 * Rotanın GPX dosyasını indirip Android'in paylaş menüsünü açar: WhatsApp'a, Drive'a ya da
 * başka bir yürüyüş uygulamasına gönderilebilir. Dosya önbelleğe yazılır; telefon yer
 * gerekince kendisi siler.
 */
export async function shareTrailGpx(trailId: string) {
  const gpx = await api.getTrailGpx(trailId);

  const file = new File(Paths.cache, gpx.fileName);
  file.create({ overwrite: true }); // aynı rota ikinci kez paylaşılırsa eskisinin üstüne yaz
  await file.write(gpx.content);

  await Sharing.shareAsync(file.uri, { mimeType: 'application/gpx+xml', dialogTitle: t.trail.gpxShare });
}
