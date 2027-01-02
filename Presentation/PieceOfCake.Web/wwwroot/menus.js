// Closes the button "Apply to everyone" in Menus/MealList.razor when people press anywhere else.
// The browser only closes it when they press the numbers again.

// Not "click", because Safari on a phone leaves that out for most parts of a page. Scrolling doesn't count.
document.addEventListener('pointerup', event => {
    for (const open of document.querySelectorAll('.who[open]')) {
        if (!open.contains(event.target)) {
            open.open = false;
        }
    }
});
