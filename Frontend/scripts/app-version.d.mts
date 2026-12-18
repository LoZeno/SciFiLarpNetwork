export function versionFrom(buildProps: string, commit: string | null): string;
export function commitFrom(read: (path: string) => string | null): string | null;
export function buildCommit(read: ((path: string) => string | null) | null): string | null;
export function gitDirectoryPointer(text: string): string | null;
export function appVersionDefine(): { __APP_VERSION__: string };
