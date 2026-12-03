export interface AppVersion {
  id: number;
  platform: string;
  minVersion: string;
  latestVersion: string;
  forceUpdate: boolean;
  updateMessage?: string;
  updatedAt: string;
}

export interface CreateAppVersion {
  platform: string;
  minVersion: string;
  latestVersion: string;
  forceUpdate: boolean;
  updateMessage?: string;
}

export interface UpdateAppVersion {
  minVersion: string;
  latestVersion: string;
  forceUpdate: boolean;
  updateMessage?: string;
}
