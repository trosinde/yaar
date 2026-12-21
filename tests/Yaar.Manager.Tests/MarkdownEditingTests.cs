using Yaar.Manager.Core;

namespace Yaar.Manager.Tests;

/// <summary>What the buttons and keys of the Markdown editor do to the text (change change-finding-decision-area, D7).</summary>
public class MarkdownEditingTests
{
    [Fact]
    public void Link_on_a_selection_puts_the_cursor_where_the_address_goes()
    {
        var edit = MarkdownEditing.Link("see guideline", 4, 9);

        Assert.Equal("see [guideline]()", edit.Text);
        Assert.Equal(16, edit.SelectionStart);
        Assert.Equal(0, edit.SelectionLength);
    }

    [Fact]
    public void Link_without_a_selection_puts_the_cursor_in_the_brackets() =>
        Assert.Equal(new TextEdit("see []()", 5), MarkdownEditing.Link("see ", 4, 0));

    [Fact]
    public void Bold_keeps_the_text_selected_and_without_a_selection_the_cursor_goes_between_the_marks()
    {
        Assert.Equal(new TextEdit("a **word** b", 4, 4), MarkdownEditing.Bold("a word b", 2, 4));
        Assert.Equal(new TextEdit("a ****", 4, 0), MarkdownEditing.Bold("a ", 2, 0));
    }

    [Fact]
    public void Code_on_one_line_is_inline_and_on_several_lines_a_block()
    {
        Assert.Equal(new TextEdit("call `Run` now", 6, 3), MarkdownEditing.Code("call Run now", 5, 3));
        Assert.Equal("x\n```\na\nb\n```\ny", MarkdownEditing.Code("x\na\nb\ny", 2, 3).Text);
        Assert.Equal(new TextEdit("``", 1), MarkdownEditing.Code("", 0, 0));
    }

    [Fact]
    public void List_marks_every_selected_line_or_the_line_of_the_cursor()
    {
        Assert.Equal("- one\n- two", MarkdownEditing.List("one\ntwo", 0, 7).Text);
        Assert.Equal("intro\n- one", MarkdownEditing.List("intro\none", 8, 0).Text);
        Assert.Equal("- one\n- two", MarkdownEditing.List("- one\ntwo", 0, 9).Text);
    }

    [Fact]
    public void Enter_in_a_list_starts_the_next_entry_and_on_an_empty_one_ends_the_list()
    {
        Assert.Equal(new TextEdit("- one\n- ", 8), MarkdownEditing.ContinueList("- one", 5));
        Assert.Equal("1. one\n2. ", MarkdownEditing.ContinueList("1. one", 6)!.Text);
        Assert.Equal(new TextEdit("- one\n", 6), MarkdownEditing.ContinueList("- one\n- ", 8));
        Assert.Null(MarkdownEditing.ContinueList("plain", 5));
        Assert.Null(MarkdownEditing.ContinueList("- one", 2));
    }

    [Fact]
    public void An_address_pasted_over_a_word_becomes_a_link()
    {
        Assert.Equal("see [guideline](https://dev.example.local/wiki/logging)",
            MarkdownEditing.PasteAddress("see guideline", 4, 9, "https://dev.example.local/wiki/logging")!.Text);
        Assert.Null(MarkdownEditing.PasteAddress("see guideline", 4, 0, "https://dev.example.local/wiki/logging"));
        Assert.Null(MarkdownEditing.PasteAddress("see guideline", 4, 9, "some text"));
        Assert.Null(MarkdownEditing.PasteAddress("see guideline", 4, 9, "file:///c:/run.exe"));
    }
}
