import { useEffect, useState, type ComponentProps } from 'react';
import { Marker } from 'react-native-maps';

/** Android'in yazıyı çizmesi için tanınan süre; sonra işaret dondurulur. */
const SETTLE_MS = 500;

/**
 * İçinde yazı ya da emoji olan harita işareti.
 *
 * Android işaretin resmini bir kez çekip onu gösterir. `tracksViewChanges={false}` ile başlarsak resim
 * yazı çizilmeden çekilir ve balon boş görünür. Bu yüzden ilk yarım saniye canlı çiziyoruz, sonra
 * donduruyoruz (sürekli canlı çizim çok işaretli haritada telefonu yorar). İçerik değişecekse işaretin
 * `key`'ini değiştirin: yeni işaret yeniden çizilir.
 */
export function SnapshotMarker(props: ComponentProps<typeof Marker>) {
  const [tracking, setTracking] = useState(true);

  useEffect(() => {
    const id = setTimeout(() => setTracking(false), SETTLE_MS);
    return () => clearTimeout(id);
  }, []);

  return <Marker {...props} tracksViewChanges={tracking} />;
}
