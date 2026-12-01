use leptos::prelude::*;

#[derive(Clone, Copy)]
pub struct Locale {
    german: ReadSignal<bool>,
    set_german: WriteSignal<bool>,
}

impl Locale {
    pub fn is_german(self) -> bool {
        self.german.get()
    }

    pub fn set_german(self, german: bool) {
        self.set_german.set(german);
    }
}

pub fn create_locale(german: bool) -> Locale {
    let (read, write) = signal(german);
    Locale {
        german: read,
        set_german: write,
    }
}

pub fn use_locale() -> Locale {
    use_context::<Locale>().unwrap_or_else(|| create_locale(false))
}

pub fn text(
    locale: Locale,
    english: &'static str,
    german: &'static str,
) -> impl Fn() -> &'static str {
    move || {
        if locale.is_german() { german } else { english }
    }
}

pub fn translate(locale: Locale, english: &str, german: &str) -> String {
    if locale.is_german() {
        german.to_owned()
    } else {
        english.to_owned()
    }
}
