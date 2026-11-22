// 追跡下と追跡外(無視するものを除く)の .md の、リンクとアンカーを lychee で確かめる。
import { spawnSync } from 'node:child_process';
import { statSync } from 'node:fs';

const listed = spawnSync('git',
    ['-c', 'core.quotepath=off', 'ls-files', '--cached', '--others', '--exclude-standard', '--', '*.md'],
    { encoding: 'utf8' });
if (listed.status !== 0) {
    console.error('文書の一覧を読めない。' + (listed.stderr || ''));
    process.exit(1);
}

const documents = listed.stdout.split(/\r?\n/).filter((path) => {
    if (path === '') return false;

    try {
        return statSync(path).isFile();
    } catch (failure) {
        if (failure.code === 'ENOENT') return false;

        console.error(`文書を読めない: ${path}: ${failure.message}`);
        process.exit(1);
    }
});

const ran = spawnSync('lychee', ['--offline', '--no-progress', '--include-fragments', ...documents],
    { stdio: 'inherit' });
if (ran.error) {
    console.error('lychee を起動できない: ' + ran.error.message);
    process.exit(1);
}

process.exit(ran.status ?? 1);
