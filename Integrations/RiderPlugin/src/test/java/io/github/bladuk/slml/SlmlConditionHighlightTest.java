package io.github.bladuk.slml;

import java.util.List;
import java.util.Set;
import java.util.regex.Matcher;

/** Dependency-free token smoke tests; full PSI completion behavior requires Rider. */
public final class SlmlConditionHighlightTest
{
    public static void main(String[] args)
    {
        checkConditions();
        checkLoopSyntax();
        checkBindingSyntax();
        checkComponentSyntax();
        checkTransitionAttributes();
        System.out.println("PASS conditions, loop declarations, component bindings, and transition attributes");
    }

    private static void checkConditions()
    {
        for (String text : new String[] { "'Global.Enabled'", "\"Local.Enabled\"", "&quot;Player.IsAlive&quot;", "'it\\'s'", "&quot;a\\&quot;b&quot;" })
        {
            Matcher matcher = SlmlSyntax.ConditionToken.matcher(text);
            check(matcher.matches() && matcher.group("quote") != null && matcher.group("root") == null,
                "Expected one string token: " + text);
        }

        for (String[] operators : new String[][] { { "&&", "<=" }, { "&amp;&amp;", "&lt;=" } })
        {
            String text = "Global.Enabled " + operators[0] + " (player.Health " + operators[1] + " 50 || index == 0)";
            Matcher matcher = SlmlSyntax.ConditionToken.matcher(text);
            int roots = 0;
            int matchedOperators = 0;
            while (matcher.find())
            {
                if (matcher.group("root") != null)
                    roots++;
                if (matcher.group().equals(operators[0]) || matcher.group().equals(operators[1]))
                    matchedOperators++;
            }
            check(roots == 3 && matchedOperators == 2, "Expected three roots and both operators: " + text);
        }
    }

    private static void checkLoopSyntax()
    {
        String text = " ( player , index ) in team.Players";
        Matcher loop = SlmlSyntax.loopDeclaration(text);
        check(loop != null && loop.group(SlmlSyntax.loopItemGroup(loop)).equals("player") && loop.group("index").equals("index"),
            "Expected two declaration aliases.");
        Matcher path = SlmlSyntax.PathToken.matcher(text).region(loop.end(), text.length());
        check(path.matches() && path.group("root").equals("team") && path.group("path").equals(".Players"),
            "Expected a source path.");
        for (String invalid : new String[] { "(item, item) in ", "item of ", "Player in ", "2item in " })
            check(SlmlSyntax.loopDeclaration(invalid) == null, "Accepted invalid declaration: " + invalid);
        check(!SlmlMarkup.attributes("Canvas").containsKey(SlmlMarkup.LoopDirective), "Unexpected Canvas directive.");
        check(SlmlMarkup.attributes("Text").containsKey(SlmlMarkup.LoopDirective)
                && SlmlMarkup.attributes("Element").containsKey(SlmlMarkup.LoopDirective),
            "Expected list attributes on Text and Element.");
    }

    private static void checkBindingSyntax()
    {
        Set<String> aliases = Set.of("player", "rowIndex");
        check(SlmlMarkup.isScopedPath("player", ".Nickname", aliases, true), "A named alias may use the explicit wrapper.");
        check(SlmlMarkup.isScopedPath("rowIndex", "", aliases, false), "A bare index is a valid alias.");
        check(!SlmlMarkup.isScopedPath("Player", "", aliases, false), "The model root still requires a property.");
        check(!SlmlMarkup.isScopedPath("rowIndex", "", Set.of(), false), "An out of scope index is not a root.");

        Matcher formatted = SlmlSyntax.BindingBody.matcher("rowIndex:D2");
        check(formatted.matches() && formatted.group("format").equals("D2"), "Expected a format token.");
        Matcher explicit = SlmlSyntax.BindingBody.matcher("Binding player.Nickname ");
        check(explicit.matches() && explicit.group("keyword").equals("Binding"), "Expected the legacy binding wrapper.");
        var afterText = SlmlSyntax.activeBinding("{rowIndex}. &amp; {{pla", true);
        check(afterText != null && afterText.root().equals("pla") && afterText.braces() == 2, "Expected completion in the second placeholder.");
        var explicitAfterText = SlmlSyntax.activeBinding("{rowIndex}. {Binding pla", true);
        check(explicitAfterText != null && explicitAfterText.root().equals("pla") && explicitAfterText.explicit(),
            "Expected completion in a later explicit binding.");
        check(SlmlSyntax.activeBinding("{rowIndex}. {pla", false) == null, "Style attributes only allow whole-value bindings.");
        check(SlmlSyntax.activeBinding("{}literal {pla", true) == null, "The literal escape disables completion.");
    }

    private static void check(boolean condition, String message)
    {
        if (!condition)
            throw new AssertionError(message);
    }

    private static void checkComponentSyntax()
    {
        check(SlmlMarkup.childTags("").contains("Component"), "Component is a valid document root.");
        check(SlmlMarkup.childTags("Canvas").contains("Component"), "Canvas accepts component imports.");
        check(SlmlMarkup.childTags("Component").contains("Prop"), "Component definitions accept prop declarations.");
        check(SlmlMarkup.attributes("Component").keySet().containsAll(Set.of("Name", "Source")), "Import attributes are missing.");
        check(SlmlMarkup.attributes("Prop").get("Optional").contains("true"), "Optional accepts a boolean.");
        check(SlmlSyntax.loopDeclaration("Props in Global.Items ") == null, "Props is reserved.");
        Set<String> props = Set.of("Stats");
        check(SlmlMarkup.isScopedPath("Props", ".Stats.Name", Set.of(), props, true), "Props supports property paths.");
        check(!SlmlMarkup.isScopedPath("Props", ".Missing", Set.of(), props, true), "An undeclared prop is out of scope.");
        check(!SlmlMarkup.isScopedPath("Props", ".Stats", Set.of(), false), "Props is out of scope in a canvas.");
        check("St".equals(SlmlSyntax.propNamePrefix("Props.St", false, Set.of())), "Complete the declared prop after Props.");
        check(SlmlSyntax.propNamePrefix("props.St", false, Set.of()) == null, "Explicit bindings use uppercase Props.");
    }

    private static void checkTransitionAttributes()
    {
        for (String tag : Set.of("Canvas", "Element", "Text"))
        {
            var attributes = SlmlMarkup.attributes(tag);
            for (String name : Set.of("Transition", "Transition.Enter", "Transition.Exit"))
                check(attributes.getOrDefault(name, List.of()).contains("none"), "Missing " + name + " on " + tag);
        }
    }
}
