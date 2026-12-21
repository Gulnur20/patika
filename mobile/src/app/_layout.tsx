import { DarkTheme, DefaultTheme, Stack, ThemeProvider, type Theme } from 'expo-router';
import { StatusBar } from 'expo-status-bar';

import { colors, useThemeScheme, type Scheme } from '@/lib/theme';
// Arka plan konum görevinin uygulama açılır açılmaz tanımlanması gerekiyor.
import '@/features/recording/tracker';
import { auth } from '@/features/auth/store';
import { pendingPhotos } from '@/features/photos/pendingPhotos';

// Kayıtlı oturumu (token) telefonun güvenli deposundan erkenden okumaya başla. Sonra, yürüyüşte
// çekilip internet olmadığı için yüklenemeyen fotoğraflar varsa onları sessizce tekrar dene.
void auth
  .ensureLoaded()
  .then(() => (auth.getState().status === 'signedIn' ? pendingPhotos.upload() : null))
  .catch((e) => console.warn('Bekleyen fotoğraflar yüklenemedi', e));

// Giriş ekranı doğrudan açılsa bile altında sekmeler olsun (geri tuşu boşa düşmesin).
export const unstable_settings = { anchor: '(tabs)' };

// Kök: sekmeler + üstte açılan giriş, rota düzenleme, fotoğraf, rota takibi ve hesap silme ekranları.
export default function RootLayout() {
  const scheme = useThemeScheme();
  return (
    <ThemeProvider value={navigationTheme(scheme)}>
      <StatusBar style={scheme === 'dark' ? 'light' : 'dark'} />
      <Stack screenOptions={{ headerTitleStyle: { color: colors.text } }}>
        <Stack.Screen name="(tabs)" options={{ headerShown: false }} />
        <Stack.Screen name="login" options={{ title: 'Hesap', presentation: 'modal' }} />
        <Stack.Screen name="edit-trail" options={{ title: 'Rotayı düzenle', presentation: 'modal' }} />
        <Stack.Screen
          name="photos"
          options={{ headerShown: false, presentation: 'fullScreenModal', animation: 'fade' }}
        />
        <Stack.Screen name="follow" options={{ headerShown: false, presentation: 'fullScreenModal' }} />
        <Stack.Screen name="reviews" options={{ title: 'Yorumlar', presentation: 'modal' }} />
        <Stack.Screen name="delete-account" options={{ title: 'Hesabı sil', presentation: 'modal' }} />
      </Stack>
    </ThemeProvider>
  );
}

/** Başlık çubuğu, sekme çubuğu ve ekran zemini bizim renklerimizle (gezinme kütüphanesinin teması). */
function navigationTheme(scheme: Scheme): Theme {
  const base = scheme === 'dark' ? DarkTheme : DefaultTheme;
  return {
    ...base,
    colors: {
      ...base.colors,
      primary: colors.primaryDark,
      background: colors.background,
      card: colors.card,
      text: colors.text,
      border: colors.border,
    },
  };
}
