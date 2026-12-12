// 渡した .mjs をモジュールとして構文だけ読み、読めないものを並べる。実行はしない。
import { spawnSync } from 'node:child_process';
import { readFileSync } from 'node:fs';
import { SourceTextModule } from 'node:vm';

const bad = [];
for (const file of process.argv.slice(2)) {
    try {
        new SourceTextModule(readFileSync(file, 'utf8'), { identifier: file });
    } catch {
        // SourceTextModule の構文エラーは位置を持たない。
        const checked = spawnSync(process.execPath, ['--check', file], { encoding: 'utf8' });
        bad.push(file + ': ' + (checked.stderr || checked.stdout || '').trim().split(/\r?\n/).join('; '));
    }
}

if (bad.length > 0) {
    console.error(bad.join('\n'));
    process.exit(1);
}
