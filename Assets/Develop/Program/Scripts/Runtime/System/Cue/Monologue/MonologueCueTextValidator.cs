using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

/// <summary>
/// 独り言の文字数、改行、装飾タグを検証します。
/// </summary>
public static class MonologueCueTextValidator
{
    // 1ページの最大行数と1行の最大文字数
    public const int MAX_LINES = 3;
    public const int MAX_CHARACTERS_PER_LINE = 32;

    // 対応する標準Rich Textタグ（太字、RGB/RGBA色指定）
    private static readonly Regex COLOR_TAG = new(@"^<color=#[0-9a-fA-F]{6}([0-9a-fA-F]{2})?>$", RegexOptions.CultureInvariant);

    /// <summary>
    /// テキストの書式と表示文字数を検証します。
    /// </summary>
    /// <param name="text">入力文章。</param>
    /// <param name="error">検証エラー。</param>
    /// <returns>true：有効。false：無効。</returns>
    public static bool TryValidate(string text, out string error)
    {
        if (!TryGetPlainText(text, out string plainText, out error))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(plainText))
        {
            error = "表示文章を入力してください。";
            return false;
        }

        // 改行コードを統一し、装飾を除いた文字数を確認する
        string[] lines = plainText.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        if (lines.Length > MAX_LINES)
        {
            error = $"最大{MAX_LINES}行までです（現在{lines.Length}行）。";
            return false;
        }

        for (int i = 0; i < lines.Length; ++i)
        {
            int count = new StringInfo(lines[i]).LengthInTextElements;
            if (count > MAX_CHARACTERS_PER_LINE)
            {
                error = $"{i + 1}行目は最大{MAX_CHARACTERS_PER_LINE}文字です（現在{count}文字）。";
                return false;
            }
        }

        error = string.Empty;
        return true;
    }

    /// <summary>
    /// 対応タグの入れ子を検証し、表示文字のみを抽出します。
    /// </summary>
    /// <param name="text">入力文章。</param>
    /// <param name="plainText">タグを除いた文章。</param>
    /// <param name="error">検証エラー。</param>
    /// <returns>true：抽出成功。false：未対応または不正なタグ。</returns>
    public static bool TryGetPlainText(string text, out string plainText, out string error)
    {
        text ??= string.Empty;
        var builder = new StringBuilder(text.Length);
        var tags = new Stack<string>();
        plainText = string.Empty;
        error = string.Empty;

        for (int i = 0; i < text.Length; ++i)
        {
            if (text[i] != '<')
            {
                builder.Append(text[i]);
                continue;
            }

            // タグ全体を取り出して対応する閉じタグを管理する
            int end = text.IndexOf('>', i + 1);
            if (end < 0)
            {
                error = "閉じていない装飾タグがあります。";
                return false;
            }

            string tag = text.Substring(i, end - i + 1);
            if (tag == "<b>")
            {
                tags.Push("</b>");
            }
            else if (COLOR_TAG.IsMatch(tag))
            {
                tags.Push("</color>");
            }
            else if (tag == "</b>" || tag == "</color>")
            {
                if (tags.Count == 0 || tags.Pop() != tag)
                {
                    error = $"タグの閉じ方が不正です: {tag}";
                    return false;
                }
            }
            else
            {
                error = $"未対応のタグです: {tag}";
                return false;
            }

            i = end;
        }

        if (tags.Count > 0)
        {
            error = $"閉じタグが必要です: {tags.Peek()}";
            return false;
        }

        plainText = builder.ToString();
        return true;
    }
}
