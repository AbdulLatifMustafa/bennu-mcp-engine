import { UserConfig as Config } from './types';

export function sanitize(input: string): string {
    const trimmed = input.trim();
    return trimmed;
}

export function executeQuery(queryStr: string): void {
    const target = queryStr;
    eval(target);
}
