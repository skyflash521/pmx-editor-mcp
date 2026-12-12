// Claude Code の PreToolUse フック。
import { readFileSync } from 'node:fs';

const command = JSON.parse(readFileSync(0, 'utf8')).tool_input?.command ?? '';

const start = String.raw`(?:^|[\n;|&(]|\s--\s|\s-l?c\s+["'])\s*(?:timeout\s+\S+\s+)?`;
const folder = String.raw`["']?(?:[^\s"']*[/\\])?`;
const launch = new RegExp(start + '(?:' + [
    String.raw`(?:pwsh|powershell)(?:\.exe)?\s+(?:[^\n;|&]*?-(?:File|Command|c)\s+)?${folder}verify\.ps1\b`,
    String.raw`node(?:\.exe)?\s+${folder}verify\.mjs\b(?![^\n;|&]*--set\s+["']?live\b)`,
    String.raw`(?<!--\s+)${folder}verify\.ps1\b`,
].join('|') + ')', 'gi');

const refused = [...command.matchAll(launch)].some((found) => {
    const rest = command.slice(found.index + found[0].length).split('\n')[0];
    const [given] = rest.split(/[;|&#]/);
    const all = /\W-All\b/i.test(given);

    return !(all ? /\s#\s*release\b/ : /\s#\s*before-commit\b/).test(rest);
});

if (refused) {
    console.error(`常設の検査をいま走らせる必要があるかを、次の順に確かめろ。最初に当たったものに従う。

1. [リリースの公開前の検証](docs/conventions/release.md#3-公開前の検証)をしていて、常設の検査の全件がまだ合格していない
   → 必要。省かずに走らせろ: pwsh -File scripts/verify.ps1 -All # release
2. 作業の途中、合格してから何も変えていない、変更を確定させた後のどれか
   → 不要。走らせるな。作業の途中で確かめたいことは、それを見る検査だけを走らせろ。
3. 確定させる変更が、[常設の検査](docs/conventions/verification.md#常設の検査)の表の左だけで済む
   → 不要。表の右の検査だけを走らせろ。
4. これから変更を確定させる。落ちた検査を直した後を含む
   → 必要。省かずに走らせろ: pwsh -File scripts/verify.ps1 # before-commit`);
    process.exitCode = 2;
}
