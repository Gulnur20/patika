import { Tabs } from 'expo-router';
import { StatusBar } from 'expo-status-bar';
import { Text } from 'react-native';

import { colors } from '@/lib/theme';
// Arka plan konum görevinin uygulama açılır açılmaz tanımlanması gerekiyor.
import '@/features/recording/tracker';

// Alt menü (tab bar): Keşfet · Kaydet · Geçmiş
const icon = (emoji: string) =>
  function TabIcon({ focused }: { focused: boolean }) {
    return <Text style={{ fontSize: 20, opacity: focused ? 1 : 0.5 }}>{emoji}</Text>;
  };

export default function RootLayout() {
  return (
    <>
      <StatusBar style="dark" />
      <Tabs
        screenOptions={{
          tabBarActiveTintColor: colors.primary,
          headerTitleStyle: { color: colors.text },
        }}
      >
        <Tabs.Screen name="index" options={{ title: 'Keşfet', headerShown: false, tabBarIcon: icon('🗺️') }} />
        <Tabs.Screen name="record" options={{ title: 'Kaydet', tabBarIcon: icon('🥾') }} />
        <Tabs.Screen name="history" options={{ title: 'Geçmiş', tabBarIcon: icon('📊') }} />
      </Tabs>
    </>
  );
}
