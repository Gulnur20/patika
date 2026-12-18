import { Alert } from 'react-native';

/**
 * Google Play kuralı ("prominent disclosure"): arka planda konum izni istenmeden ÖNCE, uygulamanın
 * içinde hangi verinin neden toplandığı ve uygulama kapalıyken de toplandığı açıkça söylenmeli,
 * kullanıcı da bilerek "Devam"a basmalı. Reddederse kayıt yine olur, sadece uygulama açıkken.
 */
export function confirmBackgroundLocation(): Promise<boolean> {
  return new Promise((resolve) => {
    Alert.alert(
      'Ekran kapalıyken kayıt',
      'Patika, yürüyüşünü kaydedebilmek için uygulama kapalıyken ya da kullanılmıyorken bile konum verilerini toplar.\n\n' +
        'Konumun sadece sen kayıt yaparken (Başlat ile Bitir arasında) toplanır ve rotan olarak kaydedilir. ' +
        'Rotanı sadece sen “herkese açık” seçersen başkaları görebilir. Konumun reklam için kullanılmaz, kimseyle paylaşılmaz.\n\n' +
        'Sonraki ekranda “Her zaman izin ver”i seç.',
      [
        { text: 'Hayır, teşekkürler', style: 'cancel', onPress: () => resolve(false) },
        { text: 'Devam', onPress: () => resolve(true) },
      ],
      { cancelable: true, onDismiss: () => resolve(false) },
    );
  });
}
