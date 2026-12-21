import { File } from 'expo-file-system';
import { Alert } from 'react-native';

import { api, type TrailDetails } from '@/lib/api';
import { t } from '@/lib/i18n';

const MAX_BYTES = 20 * 1024 * 1024; // sunucunun sınırıyla aynı

/** Kullanıcı vazgeçerse null. */
export async function importGpxFromDevice(): Promise<TrailDetails | null> {
  // Android'in dosya seçicisi. GPX'in kayıtlı bir türü (MIME) her telefonda yok: hepsini gösterip
  // dosyanın içeriğini sunucuya kontrol ettiriyoruz.
  const picked = await File.pickFileAsync({ mimeTypes: '*/*' });
  if (picked.canceled) return null;

  const file = picked.result;
  if (file.size != null && file.size > MAX_BYTES) throw new Error(t.history.gpxTooBig);

  const isPublic = await askVisibility();
  if (isPublic === null) return null;

  return api.importGpx(await file.text(), { isPublic, fileName: file.name });
}

/** Rotayı kimler görsün? Vazgeçilirse null. Dosyada ev adresi gibi bir başlangıç olabilir: önce gizli. */
function askVisibility(): Promise<boolean | null> {
  return new Promise((resolve) =>
    Alert.alert(
      t.history.gpxWhoTitle,
      t.history.gpxWhoBody,
      [
        { text: t.common.cancel, style: 'cancel', onPress: () => resolve(null) },
        { text: t.history.gpxPublic, onPress: () => resolve(true) },
        { text: t.history.gpxOnlyMe, onPress: () => resolve(false) },
      ],
      // Android'de diyalog dışına dokunup kapatmak da "vazgeç" sayılsın.
      { cancelable: true, onDismiss: () => resolve(null) },
    ),
  );
}
