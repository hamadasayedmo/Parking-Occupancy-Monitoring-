const arabicByCode: Record<string, string> = {
  F1: 'الدور الأول',
  F2: 'الدور الثاني',
  F3: 'الدور الثالث',
  F4: 'الدور الرابع',
  F5: 'الدور الخامس',
  GF: 'الدور الأرضي',
  B1: 'القبو الأول',
  B2: 'القبو الثاني',
  B3: 'القبو الثالث',
  B4: 'القبو الرابع',
  RF: 'السطح',
};

export function displayFloorName(code: string, name: string, lang: 'ar' | 'en'): string {
  if (lang === 'ar' && arabicByCode[code]) return arabicByCode[code];
  return name;
}
