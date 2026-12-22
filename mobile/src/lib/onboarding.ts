import AsyncStorage from '@react-native-async-storage/async-storage';

// İlk açılış rehberi bir kez gösterilir; Geçmiş ekranının altındaki "Tanıtım" ile tekrar açılabilir.
// Sürüm numarası: rehber büyük ölçüde değişirse v2 yapıp herkese bir kez daha gösterebiliriz.
const KEY = 'patika.onboarding.v1';

export const onboarding = {
  async shouldShow(): Promise<boolean> {
    try {
      return (await AsyncStorage.getItem(KEY)) === null;
    } catch {
      return false; // depo okunamıyorsa her açılışta rehber çıkmasın
    }
  },
  markSeen(): Promise<void> {
    return AsyncStorage.setItem(KEY, new Date().toISOString()).catch(() => {});
  },
};
