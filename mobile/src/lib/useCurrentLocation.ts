import * as Location from 'expo-location';
import { useEffect, useState } from 'react';

export type Coords = { latitude: number; longitude: number };

type State =
  | { status: 'loading' }
  | { status: 'denied' }
  | { status: 'error'; message: string }
  | { status: 'ready'; coords: Coords };

/**
 * Ekran açılınca bir kez konum izni ister ve kullanıcının şu anki konumunu bulur.
 * (Yürürken sürekli takip, kayıt ekranında ayrıca yapılacak.)
 */
export function useCurrentLocation(): State {
  const [state, setState] = useState<State>({ status: 'loading' });

  useEffect(() => {
    let cancelled = false;

    (async () => {
      try {
        const { status } = await Location.requestForegroundPermissionsAsync();
        if (status !== 'granted') {
          if (!cancelled) setState({ status: 'denied' });
          return;
        }

        // Önce hızlıca son bilinen konumu göster, sonra daha doğrusunu al.
        const last = await Location.getLastKnownPositionAsync();
        if (last && !cancelled) setState({ status: 'ready', coords: last.coords });

        const current = await Location.getCurrentPositionAsync({ accuracy: Location.Accuracy.Balanced });
        if (!cancelled) setState({ status: 'ready', coords: current.coords });
      } catch (e) {
        if (!cancelled) setState({ status: 'error', message: e instanceof Error ? e.message : String(e) });
      }
    })();

    return () => {
      cancelled = true;
    };
  }, []);

  return state;
}
