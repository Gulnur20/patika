import { Alert } from 'react-native';
import { t } from '@/lib/i18n';

/**
 * Google Play kuralı ("prominent disclosure"): arka planda konum izni istenmeden ÖNCE, uygulamanın
 * içinde hangi verinin neden toplandığı ve uygulama kapalıyken de toplandığı açıkça söylenmeli,
 * kullanıcı da bilerek "Devam"a basmalı. Reddederse kayıt yine olur, sadece uygulama açıkken.
 */
export function confirmBackgroundLocation(): Promise<boolean> {
  return new Promise((resolve) => {
    Alert.alert(
      t.record.disclosureTitle,
      t.record.disclosureBody,
      [
        { text: t.record.disclosureDecline, style: 'cancel', onPress: () => resolve(false) },
        { text: t.record.disclosureContinue, onPress: () => resolve(true) },
      ],
      { cancelable: true, onDismiss: () => resolve(false) },
    );
  });
}
