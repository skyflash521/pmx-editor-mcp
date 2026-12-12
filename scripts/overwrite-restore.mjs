// 受入の段 writeText が書き換えるファイルの控えと、書き換える前の中身への戻し。
// 直接起動すると、渡したディレクトリの下に残った書き換えを、書き換えたままのものに限って戻す。
import fs from "node:fs";
import path from "node:path";
import process from "node:process";
import url from "node:url";

/**
 * 書き換える前の中身の控え・書き換える前に無かった印・書き換えた中身の写し・置き換える前の新しい中身の、
 * 名前の接尾辞。
 */
const ORIGINAL_SUFFIX = ".pmx-editor-mcp-original";
const ABSENT_SUFFIX = ".pmx-editor-mcp-absent";
const WRITTEN_SUFFIX = ".pmx-editor-mcp-written";
const NEW_SUFFIX = ".pmx-editor-mcp-new";

/**
 * ファイルを text へ書き換える。前の書き換えが戻されずに残っていれば先に戻し、そのうえで書き換える前の
 * 中身を控える。
 */
export function keepAndWrite(target, text) {
    restore(target);

    fs.mkdirSync(path.dirname(target), { recursive: true });
    if (fs.existsSync(target)) {
        fs.copyFileSync(target, target + ORIGINAL_SUFFIX);
    } else {
        fs.writeFileSync(target + ABSENT_SUFFIX, "");
    }

    fs.writeFileSync(target + WRITTEN_SUFFIX, text, "utf8");
    fs.writeFileSync(target, text, "utf8");
}

/**
 * keepAndWrite で書き換えたファイルを、書き換える前の中身へ戻す。既に戻し終えていれば、残った控えを片付ける
 * だけにする。今の中身が書き換えたままでも戻し終えたものでもなければ、ファイルにも控えにも触らずに例外を投げる。
 * 戻せなかったときも例外を投げ、控えを残す。
 */
export function restore(target) {
    const written = target + WRITTEN_SUFFIX;
    if (!fs.existsSync(written)) return;

    const kept = target + ORIGINAL_SUFFIX;
    const absent = target + ABSENT_SUFFIX;
    const now = fs.existsSync(target) ? fs.readFileSync(target) : null;
    if (fs.existsSync(kept)) {
        if (now === null || !now.equals(fs.readFileSync(kept))) {
            if (now === null || !now.equals(fs.readFileSync(written))) {
                throw new Error("書き換えた後に中身が変わっているので戻さない。書き換える前の中身の控えは "
                    + kept + " に残した。");
            }

            fs.copyFileSync(kept, target + NEW_SUFFIX);
            fs.renameSync(target + NEW_SUFFIX, target);
        }

        fs.rmSync(kept);
    } else if (fs.existsSync(absent)) {
        if (now !== null) {
            if (!now.equals(fs.readFileSync(written))) {
                throw new Error("書き換えた後に中身が変わっているので消さない。書き換える前は無かった印は "
                    + absent + " に残した。");
            }

            fs.rmSync(target);
        }

        fs.rmSync(absent);
    }

    fs.rmSync(target + NEW_SUFFIX, { force: true });
    fs.rmSync(written);
}

/** ディレクトリの下に残った書き換えをすべて戻す。戻せなかったものの数を返す。 */
export function restoreUnder(root) {
    let failed = 0;
    for (const entry of fs.readdirSync(root, { withFileTypes: true, recursive: true })) {
        if (!entry.isFile() || !entry.name.endsWith(WRITTEN_SUFFIX)) continue;

        const found = path.join(entry.parentPath, entry.name);
        const target = found.slice(0, found.length - WRITTEN_SUFFIX.length);
        try {
            restore(target);
        } catch (thrown) {
            console.error("書き換えたファイルを戻せない(" + target + "): " + thrown.message);
            failed++;
        }
    }

    return failed;
}

if (process.argv[1] && url.pathToFileURL(process.argv[1]).href === import.meta.url) {
    const root = process.argv[2];
    process.exit(root && fs.existsSync(root) && restoreUnder(root) > 0 ? 1 : 0);
}
