const NETWORK_ERROR_MESSAGE = 'No internet connection. Please check your network and try again.';

export function getApiErrorMessage(error: unknown, fallback = 'Something went wrong. Please try again.'):
  string {
  if (!error) {
    return fallback;
  }

  // Detect network errors (status 0 = no connection / CORS / DNS failure)
  const httpErr = error as { status?: number };
  if (httpErr.status === 0) {
    return NETWORK_ERROR_MESSAGE;
  }

  const candidate = error as { message?: string; error?: unknown };

  if (typeof candidate === 'string') {
    return candidate;
  }

  const nested = candidate?.error as
    | string
    | { Message?: string; message?: string; error?: string; Errors?: string[]; errors?: string[] }
    | undefined;

  if (typeof nested === 'string') {
    return nested;
  }

  if (nested) {
    if (typeof nested.error === 'string' && nested.error.length > 0) {
      return nested.error;
    }

    if (Array.isArray(nested.errors) && nested.errors.length) {
      return nested.errors.join(' ');
    }

    if (nested.errors && typeof nested.errors === 'object' && !Array.isArray(nested.errors)) {
      const msgs = Object.values(nested.errors as Record<string, string[]>).flat();
      if (msgs.length) return msgs.join(' ');
    }

    if (Array.isArray(nested.Errors) && nested.Errors.length) {
      return nested.Errors.join(' ');
    }

    if (nested.Errors && typeof nested.Errors === 'object' && !Array.isArray(nested.Errors)) {
      const msgs = Object.values(nested.Errors as Record<string, string[]>).flat();
      if (msgs.length) return msgs.join(' ');
    }

    if (nested.message) {
      return nested.message;
    }

    if (nested.Message) {
      return nested.Message;
    }
  }

  if (candidate?.message) {
    return candidate.message;
  }

  return fallback;
}
