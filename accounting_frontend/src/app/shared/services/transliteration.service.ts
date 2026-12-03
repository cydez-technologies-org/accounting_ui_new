import { Injectable } from '@angular/core';
import { Observable, of } from 'rxjs';

/** Map regional language names to Google Input Tools transliteration codes */
const LANGUAGE_CODES: Record<string, string> = {
  'Hindi': 'hi-t-i0-und',
  'Malayalam': 'ml-t-i0-und',
  'Tamil': 'ta-t-i0-und',
  'Telugu': 'te-t-i0-und',
  'Kannada': 'kn-t-i0-und',
  'Marathi': 'mr-t-i0-und',
  'Gujarati': 'gu-t-i0-und',
  'Bengali': 'bn-t-i0-und',
  'Punjabi': 'pa-t-i0-und'
};

/** Counter for unique JSONP callback names */
let jsonpCounter = 0;

@Injectable({ providedIn: 'root' })
export class TransliterationService {

  /** Returns the Google Input Tools language code for a given language name, or null if unsupported */
  getLanguageCode(language: string | null | undefined): string | null {
    if (!language) return null;
    return LANGUAGE_CODES[language] ?? null;
  }

  /** Whether transliteration is supported for this language */
  isSupported(language: string | null | undefined): boolean {
    return this.getLanguageCode(language) !== null;
  }

  /**
   * Get transliteration suggestions for the given text in the specified regional language.
   * Uses Google Input Tools API via JSONP to bypass CORS.
   */
  transliterate(text: string, language: string): Observable<string[]> {
    const langCode = this.getLanguageCode(language);
    if (!langCode || !text.trim()) return of([]);

    return new Observable<string[]>(subscriber => {
      const callbackName = `__translitCb${++jsonpCounter}`;
      const script = document.createElement('script');

      const cleanup = () => {
        delete (window as any)[callbackName];
        script.remove();
      };

      (window as any)[callbackName] = (response: any) => {
        cleanup();
        try {
          // Response format: ["SUCCESS",[["inputText",["suggestion1","suggestion2",...],{},{}]]]
          if (response && response[0] === 'SUCCESS' && response[1]?.[0]?.[1]) {
            subscriber.next(response[1][0][1] as string[]);
          } else {
            subscriber.next([]);
          }
        } catch {
          subscriber.next([]);
        }
        subscriber.complete();
      };

      const url = `https://inputtools.google.com/request?text=${encodeURIComponent(text.trim())}&itc=${langCode}&num=8&cp=0&cs=1&ie=utf-8&oe=utf-8&app=demopage&cb=${callbackName}`;
      script.src = url;
      script.onerror = () => {
        cleanup();
        subscriber.next([]);
        subscriber.complete();
      };

      document.body.appendChild(script);

      // Timeout after 8 seconds
      const timer = setTimeout(() => {
        if ((window as any)[callbackName]) {
          cleanup();
          subscriber.next([]);
          subscriber.complete();
        }
      }, 8000);

      return () => {
        clearTimeout(timer);
        cleanup();
      };
    });
  }
}
