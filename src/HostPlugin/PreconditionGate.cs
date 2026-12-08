using System;
using System.Collections.Generic;

namespace PmxEditorMcp
{
    public static class PreconditionGate
    {
        /// <summary>
        /// 満たしていれば真。満たしていなければ偽で、拒否の理由を <paramref name="message"/> に
        /// 持たせる。<paramref name="counted"/> は種別ごとに読んだもの——いま選ばれているものの数、
        /// 絞込の一覧に並んでいる項目の数、元に戻せる操作かやり直せる操作の残りの数、
        /// TransformView の一覧で選ばれているボーンの位置(選ばれていなければ -1)——で、読めなかったときは
        /// null とする。<paramref name="modified"/> は修飾キーが押されているかどうか。
        /// </summary>
        public static bool TryAccept(
            PreconditionKind kind,
            int? counted,
            bool modified,
            out string message)
        {
            return TryAccept(kind, counted, modified, null, out message);
        }

        /// <param name="pointed">
        /// その一覧を位置で指す呼び出しが渡した位置。位置で指さない呼び出しでは null。
        /// </param>
        public static bool TryAccept(
            PreconditionKind kind,
            int? counted,
            bool modified,
            IList<long> pointed,
            out string message)
        {
            string code;

            return TryAccept(kind, counted, modified, pointed, out code, out message);
        }

        public static bool TryAccept(
            PreconditionKind kind,
            int? counted,
            bool modified,
            IList<long> pointed,
            out string code,
            out string message)
        {
            code = ToolEnvelope.NotApplicable;
            message = null;
            if (kind == PreconditionKind.SavedEdits)
            {
                throw new ArgumentException("閉じる前の確かめは TryClosable で行う。", nameof(kind));
            }

            if (kind == PreconditionKind.ListedParts)
            {
                return TryListed(counted, out message) && TryInside(counted, pointed, out code, out message);
            }

            if (kind == PreconditionKind.UndoHistory)
            {
                return TryRemaining(counted, out message);
            }

            if (kind == PreconditionKind.TransformedBone)
            {
                return TryChosenBone(counted, modified, out message);
            }

            if (kind == PreconditionKind.HeldModifiers)
            {
                if (modified)
                {
                    message = "修飾キーが押されている間は、結果がその押し方で変わるので呼べない。"
                        + "キーを放してから呼ぶ。";

                    return false;
                }

                return true;
            }

            if (kind != PreconditionKind.PickedObjects)
            {
                return true;
            }

            int? picked = counted;
            if (picked == null)
            {
                message = "いま選ばれているものを数えられなかったので、呼んでよいかを確かめられない。";

                return false;
            }

            if (modified)
            {
                message = "修飾キーが押されている間は、取り込み方がその押し方で変わるので呼べない。"
                    + "キーを放してから呼ぶ。";

                return false;
            }

            if (picked <= 0)
            {
                message = "取り込む対象が1つも選ばれていない。"
                    + "ビューで対象を選んでから呼ぶ。選ばれていないまま呼ぶと、"
                    + "エディタが一覧を空にしてよいかを尋ねる表示を出して止まる。";

                return false;
            }

            return true;
        }

        /// <summary>
        /// 絞込の一覧を相手にしてよいか。<paramref name="listed"/> はその一覧に並んでいる項目の数で、
        /// 数えられなかったときは null とする。
        /// </summary>
        private static bool TryListed(int? listed, out string message)
        {
            message = null;
            if (listed == null)
            {
                message = "絞込の一覧に並んでいる項目の数を読めなかったので、"
                    + "呼んでよいかを確かめられない。"
                    + "この数を読む呼び出しが、このバージョンのSDKでは中継を持たないか組み立てられなかった。"
                    + "sdk_status で稼働しているSDKのバージョンと中継を作れなかった行を読む。";

                return false;
            }

            if (listed <= 0)
            {
                message = "PmxViewの絞込の一覧に項目が1つも並んでいないので呼べない。"
                    + "この一覧は絞込のウィンドウを一度表示するまで組まれず、"
                    + "組まれていない間は読み取りが空を返し、書き込みはどの項目へも届かない。"
                    + "view_update_parts_select_window へ visible に真を渡して"
                    + "絞込のウィンドウを開いてから呼ぶ。"
                    + "開いても項目が並ばないなら、モデルにその種類の要素が無い。";

                return false;
            }

            return true;
        }

        /// <summary>
        /// 操作を1つ元に戻すか、やり直してよいか。<paramref name="remaining"/> は元に戻せる操作か、
        /// やり直せる操作の残りの数で、読めなかったときは null とする。
        /// </summary>
        private static bool TryRemaining(int? remaining, out string message)
        {
            message = null;
            if (remaining == null)
            {
                message = "元に戻せる操作・やり直せる操作の残りの数を読めなかったので、"
                    + "呼んでよいかを確かめられない。";

                return false;
            }

            if (remaining <= 0)
            {
                message = "戻せる操作が残っていないので呼べない。"
                    + "session_undo なら元に戻せる操作が、session_redo ならやり直せる操作が0件である。"
                    + "呼んでもエディタは何もしない。";

                return false;
            }

            return true;
        }

        /// <summary>
        /// TransformView で選んでいるボーンを動かしてよいか。<paramref name="chosen"/> は一覧で選ばれている
        /// ボーンの位置で、選ばれていなければ -1、読めなかったときは null とする。
        /// </summary>
        private static bool TryChosenBone(int? chosen, bool modified, out string message)
        {
            message = null;
            if (chosen == null)
            {
                message = "TransformView で選ばれているボーンを読めなかったので、呼んでよいかを確かめられない。";

                return false;
            }

            if (modified)
            {
                message = "修飾キーが押されている間は、動かす量の向きと倍率がその押し方で変わるので呼べない。"
                    + "キーを放してから呼ぶ。";

                return false;
            }

            if (chosen < 0)
            {
                message = "TransformView の一覧でボーンが選ばれていないので呼べない。"
                    + "motion_update_transform_view_connector の selectedBoneIndex でボーンを選んでから呼ぶ。"
                    + "表示されているボーンを一覧で選ぶと、ビューの選択も同じボーンになる。";

                return false;
            }

            return true;
        }

        private static bool TryInside(
            int? listed, IList<long> pointed, out string code, out string message)
        {
            code = ToolEnvelope.NotApplicable;
            message = null;
            if (listed == null || pointed == null)
            {
                return true;
            }

            foreach (long at in pointed)
            {
                string ignored;
                if (!PositionInput.TryWithin(
                    (int)Math.Min(Math.Max(at, int.MinValue), int.MaxValue),
                    listed.Value,
                    string.Empty,
                    out code,
                    out ignored))
                {
                    message = TargetNames.Element.Indices + " が絞込の一覧に並んでいない位置を指している: " + at
                        + "。並んでいるのは 0 から " + (listed.Value - 1) + " までの "
                        + listed.Value + " 件で、この一覧はモデルの要素の数が変わっても"
                        + "組み直されない。"
                        + "view_update_model を挟むと組み直せる——ただし絞込のウィンドウが表示されている"
                        + "ときに限る。";

                    return false;
                }
            }

            return true;
        }

        public static bool TryClosable(int? undoable, int? redoable, out string message)
        {
            message = null;
            if (undoable == null || redoable == null)
            {
                message = "元に戻せる操作とやり直せる操作の数を読めなかったので、閉じてよいかを確かめられない。"
                    + "この数を読む呼び出しが、このバージョンのSDKでは中継を持たないか組み立てられなかった。"
                    + "sdk_status で稼働しているSDKのバージョンと中継を作れなかった行を読む。";

                return false;
            }

            if (undoable > 0 || redoable > 0)
            {
                message = "元に戻せる操作が " + undoable + " 件、やり直せる操作が " + redoable
                    + " 件残っているので閉じない。"
                    + "残っていると、エディタが未保存の編集について尋ねる表示を出して止まることがあり、"
                    + "出ないと確かめられるのは両方が0件のときだけである。"
                    + "一度編集したあとは、元に戻す・やり直すでは両方を0件にできない。"
                    + "保存してから閉じるなら、session_save_pmx_file で保存したあと、同じファイルを "
                    + "session_open_pmx_file で開き直してから呼ぶ。保存しないなら、エディタ側で閉じる。";

                return false;
            }

            return true;
        }
    }
}
