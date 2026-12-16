import { File } from 'expo-file-system';
import { Alert } from 'react-native';

import { api, type TrailDetails } from '@/lib/api';

const MAX_BYTES = 20 * 1024 * 1024; // sunucunun sınırıyla aynı

/** Kullanıcı vazgeçerse null. */
export async function importGpxFromDevice(): Promise<TrailDetails | null> {
  // Android'in dosya seçicisi. GPX'in kayıtlı bir türü (MIME) her telefonda yok: hepsini gösterip
  // dosyanın içeriğini sunucuya kontrol ettiriyoruz.
  const picked = await File.pickFileAsync({ mimeTypes: '*/*' });
  if (picked.canceled) return null;

  const file = picked.result;
  if (file.size != null && file.size > MAX_BYTES) throw new Error('Dosya çok büyük (en fazla 20 MB).');

  const isPublic = await askVisibility();
  if (isPublic === null) return null;

  return api.importGpx(await file.text(), { isPublic, fileName: file.name });
}

/** Rotayı kimler görsün? Vazgeçilirse null. Dosyada ev adresi gibi bir başlangıç olabilir: önce gizli. */
function askVisibility(): Promise<boolean | null> {
  return new Promise((resolve) =>
    Alert.alert(
      'Kimler görsün?',
      'Herkese açık rotalar haritada diğer kullanıcılara da görünür.',
      [
        { text: 'Vazgeç', style: 'cancel', onPress: () => resolve(null) },
        { text: 'Herkese açık', onPress: () => resolve(true) },
        { text: 'Sadece ben', onPress: () => resolve(false) },
      ],
      // Android'de diyalog dışına dokunup kapatmak da "vazgeç" sayılsın.
      { cancelable: true, onDismiss: () => resolve(null) },
    ),
  );
}
