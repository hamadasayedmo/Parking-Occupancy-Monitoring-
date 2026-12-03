import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react';
import { messages, type Language, type Messages } from './messages';

interface LanguageContextValue {
  lang: Language;
  dir: 'rtl' | 'ltr';
  /** BCP-47 locale; Latin digits are forced so numbers read the same in both languages. */
  locale: string;
  t: Messages;
  toggleLanguage: () => void;
}

const STORAGE_KEY = 'parksol-dashboard-language';
const LanguageContext = createContext<LanguageContextValue | null>(null);

function readStoredLanguage(): Language {
  try {
    const stored = localStorage.getItem(STORAGE_KEY);
    return stored === 'en' || stored === 'ar' ? stored : 'ar'; // Arabic is the default
  } catch {
    return 'ar';
  }
}

export function LanguageProvider({ children }: { children: ReactNode }) {
  const [lang, setLang] = useState<Language>(readStoredLanguage);
  const dir = lang === 'ar' ? 'rtl' : 'ltr';

  useEffect(() => {
    document.documentElement.lang = lang;
    document.documentElement.dir = dir;
    document.title = messages[lang].app.title;
  }, [lang, dir]);

  const toggleLanguage = useCallback(() => setLang((current) => (current === 'ar' ? 'en' : 'ar')), []);

  useEffect(() => {
    try {
      localStorage.setItem(STORAGE_KEY, lang);
    } catch {
      /* storage unavailable - language just won't persist */
    }
  }, [lang]);

  const value = useMemo<LanguageContextValue>(
    () => ({
      lang,
      dir,
      locale: lang === 'ar' ? 'ar-u-nu-latn' : 'en-US',
      t: messages[lang],
      toggleLanguage,
    }),
    [lang, dir, toggleLanguage],
  );

  return <LanguageContext.Provider value={value}>{children}</LanguageContext.Provider>;
}

export function useLanguage(): LanguageContextValue {
  const ctx = useContext(LanguageContext);
  if (!ctx) throw new Error('useLanguage must be used inside LanguageProvider');
  return ctx;
}
