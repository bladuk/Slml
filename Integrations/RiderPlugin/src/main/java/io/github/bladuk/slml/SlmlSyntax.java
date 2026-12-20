package io.github.bladuk.slml;

import java.util.Set;
import java.util.regex.Matcher;
import java.util.regex.Pattern;

final class SlmlSyntax
{
    private static final String Identifier = "[\\p{L}_][\\p{L}\\p{Nd}_]*";
    static final String Path = "(?<root>" + Identifier + ")(?<path>(?:\\." + Identifier + ")*)";
    static final String BindingPrefix = "{Binding ";
    static final Pattern PathToken = Pattern.compile("\\s*" + Path + "\\s*", Pattern.UNICODE_CHARACTER_CLASS);
    static final Pattern BindingBody = Pattern.compile(
        "(?:(?<keyword>Binding) )?\\s*" + Path + "(?:\\s*:(?<format>[a-zA-Z][0-9]{0,2}))?\\s*",
        Pattern.UNICODE_CHARACTER_CLASS);
    static final Pattern ConditionToken = Pattern.compile(
        "(?<quote>['\"]|&quot;|&apos;)(?:\\\\(?:&quot;|&apos;|.)|(?!\\1).)*?\\1"
            + "|&amp;&amp;|&lt;=?|&gt;=?|&&|\\|\\||[!<>=]=?|[(){}]"
            + "|(?<![\\p{L}\\p{Nd}_.])[-+]?\\d+(?:\\.\\d+)?(?:[eE][-+]?\\d+)?"
            + "|(?<![\\p{L}\\p{Nd}_.])" + Path);
    private static final Pattern LoopDeclaration = Pattern.compile(
        "\\s*(?:\\(\\s*(?<pairItem>" + Identifier + ")\\s*,\\s*(?<index>" + Identifier + ")\\s*\\)"
            + "|(?<item>" + Identifier + "))\\s+(?<keyword>in)\\s+",
        Pattern.UNICODE_CHARACTER_CLASS);
    private static final Pattern IdentifierPrefix = Pattern.compile("(?:" + Identifier + ")?");
    private static final Set<String> ReservedAliases = Set.of("Global", "Player", "Local", "Props", "true", "false", "null");

    private SlmlSyntax()
    {
    }

    static Matcher loopDeclaration(String text)
    {
        Matcher matcher = LoopDeclaration.matcher(text);
        if (!matcher.lookingAt())
            return null;

        String item = matcher.group(loopItemGroup(matcher));
        String index = matcher.group("index");
        if (ReservedAliases.contains(item) || index != null && (ReservedAliases.contains(index) || item.equals(index)))
            return null;

        return matcher;
    }

    static String loopItemGroup(Matcher matcher)
    {
        return matcher.group("pairItem") == null ? "item" : "pairItem";
    }

    static boolean isIdentifierPrefix(String text)
    {
        return IdentifierPrefix.matcher(text).matches();
    }

    static String propNamePrefix(String text, boolean allowLowercase, Set<String> aliases)
    {
        int dot = text.indexOf('.');
        if (dot < 0)
            return null;
        String root = text.substring(0, dot);
        String name = text.substring(dot + 1);
        if ((root.equals("Props") || allowLowercase && root.equals("props")) && !aliases.contains(root)
            && isIdentifierPrefix(name))
            return name;
        return null;
    }

    static ActiveBinding activeBinding(String prefix, boolean allowMixedContent)
    {
        if (prefix.startsWith("{}"))
            return null;

        int start = prefix.lastIndexOf('{');
        if (start < 0 || start < prefix.lastIndexOf('}'))
            return null;

        int braces = 1;
        if (start > 0 && prefix.charAt(start - 1) == '{')
        {
            start--;
            braces = 2;
        }
        if (!allowMixedContent && start != 0)
            return null;

        boolean explicit = braces == 1 && prefix.startsWith(BindingPrefix, start);
        int bodyStart = start + (explicit ? BindingPrefix.length() : braces);
        String root = prefix.substring(bodyStart).stripLeading();
        return new ActiveBinding(start, braces, explicit, root);
    }

    record ActiveBinding(int start, int braces, boolean explicit, String root)
    {
    }
}
