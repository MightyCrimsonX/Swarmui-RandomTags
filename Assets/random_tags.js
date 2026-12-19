if (typeof promptTabComplete !== 'undefined') {
    promptTabComplete.registerPrefix('random_clothes', 'Insert random Danbooru attire tags from attire.csv', () => {
        return ['\nUse "<random_clothes>" to insert the configured number of attire tags, or "<random_clothes:4>" to override the count.'];
    }, true);
    promptTabComplete.registerPrefix('random_action', 'Insert random Danbooru action tags from action.csv (with requiring.txt dependencies)', () => {
        return ['\nUse "<random_action>" to insert the configured number of action tags, or "<random_action:2>" to override the count.'];
    }, true);
    promptTabComplete.registerPrefix('random_expression', 'Insert random Danbooru expression tags from expression.csv', () => {
        return ['\nUse "<random_expression>" to insert the configured number of expression tags, or "<random_expression:2>" to override the count.'];
    }, true);
    promptTabComplete.registerPrefix('random_tags', 'Insert random Danbooru attire, action, and expression tags together', () => {
        return ['\nUse "<random_tags>" to insert random tags from all three categories with requiring.txt dependencies resolved.'];
    }, true);
}
