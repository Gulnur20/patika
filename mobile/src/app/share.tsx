import * as Sharing from 'expo-sharing';
import { useLocalSearchParams } from 'expo-router';
import { useEffect, useRef, useState, type ComponentRef } from 'react';
import { ActivityIndicator, Alert, ScrollView, StyleSheet, Text, useWindowDimensions, View } from 'react-native';
import { captureRef } from 'react-native-view-shot';

import { PrimaryButton } from '@/components/FormField';
import { ShareCard } from '@/components/ShareCard';
import { useAuth } from '@/features/auth/store';
import { api, type TrailDetails } from '@/lib/api';
import { t, useLanguage } from '@/lib/i18n';
import { accentGradient, colors, shadow, themed, useAccent, useThemeScheme } from '@/lib/theme';

/** Paylaşılan resmin boyu (piksel): Instagram ve WhatsApp için yeterince net, dosya küçük. */
const IMAGE_PX = 1080;

type State =
  | { status: 'loading' }
  | { status: 'error'; message: string }
  | { status: 'ready'; trail: TrailDetails; coords: number[][] };

/**
 * Yürüyüşün resim kartı: önizleme + Paylaş. Kart ekrandaki görünümünden resme çevrilir (react-native-view-shot)
 * ve Android'in paylaş menüsü açılır: WhatsApp, Instagram, Galeri'ye kaydetme...
 */
export default function ShareScreen() {
  useThemeScheme(); // tema değişince bu ekran yeniden çizilsin (bkz. lib/theme.ts)
  useLanguage(); // dil değişince de (bkz. lib/i18n.ts)
  const accent = useAccent();
  const { id } = useLocalSearchParams<{ id: string }>();
  const session = useAuth();
  const { width } = useWindowDimensions();
  const size = Math.min(width - 32, 420);
  const cardRef = useRef<ComponentRef<typeof View>>(null);
  const [state, setState] = useState<State>({ status: 'loading' });
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    let cancelled = false;
    Promise.all([api.getTrail(id), api.getTrailPath(id)])
      .then(([trail, path]) => !cancelled && setState({ status: 'ready', trail, coords: path.geometry.coordinates }))
      .catch((e: Error) => !cancelled && setState({ status: 'error', message: e.message }));
    return () => {
      cancelled = true;
    };
  }, [id]);

  async function share() {
    setBusy(true);
    try {
      const uri = await captureRef(cardRef, {
        format: 'png',
        quality: 1,
        result: 'tmpfile',
        width: IMAGE_PX,
        height: IMAGE_PX,
      });
      await Sharing.shareAsync(uri, { mimeType: 'image/png', dialogTitle: t.screens.share });
    } catch (e) {
      Alert.alert(t.share.failed, e instanceof Error ? e.message : String(e));
    } finally {
      setBusy(false);
    }
  }

  if (state.status !== 'ready') {
    return (
      <View style={[styles.container, styles.center]}>
        {state.status === 'loading' ? (
          <ActivityIndicator color={colors.primary} />
        ) : (
          <Text style={styles.error}>{state.message}</Text>
        )}
      </View>
    );
  }

  const mine = session.status === 'signedIn' && state.trail.ownerUserName === session.user.userName;

  return (
    <ScrollView style={styles.container} contentContainerStyle={styles.content}>
      {/* collapsable={false}: Android bu kutuyu "gereksiz" diye silmesin, yoksa resmi çekilemez. */}
      <View ref={cardRef} collapsable={false} style={styles.cardShadow}>
        <ShareCard trail={state.trail} coords={state.coords} size={size} colors={accentGradient(accent)} mine={mine} />
      </View>
      <Text style={styles.hint}>{t.share.hint}</Text>
      <View style={{ width: size }}>
        <PrimaryButton title={t.share.button} onPress={share} busy={busy} />
      </View>
    </ScrollView>
  );
}

const styles = themed(() => StyleSheet.create({
  container: { flex: 1, backgroundColor: colors.background },
  center: { alignItems: 'center', justifyContent: 'center', padding: 24 },
  content: { alignItems: 'center', padding: 16, gap: 16 },
  cardShadow: { ...shadow(4), backgroundColor: colors.card },
  hint: { fontSize: 14, color: colors.muted, textAlign: 'center', lineHeight: 20 },
  error: { fontSize: 15, color: colors.danger, textAlign: 'center' },
}));
