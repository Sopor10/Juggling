use crate::i18n::{text, translate, use_locale};
use leptos::prelude::*;
use serde::{Deserialize, Serialize};

const MIN_HEIGHT: i32 = 1;
const MAX_HEIGHT: i32 = 50;

#[derive(Clone, Debug, PartialEq, Serialize, Deserialize)]
#[serde(default, rename_all = "camelCase")]
struct Settings {
    show_throw_names: bool,
    max_height: i32,
    throw_display_mode: String,
    show_pass_destinations: bool,
    show_throwing_hands: bool,
    culture: String,
}

impl Default for Settings {
    fn default() -> Self {
        Self {
            show_throw_names: true,
            max_height: 13,
            throw_display_mode: "Global".into(),
            show_pass_destinations: false,
            show_throwing_hands: false,
            culture: "en".into(),
        }
    }
}

#[component]
pub fn SettingsPage() -> impl IntoView {
    let locale = use_locale();
    let (settings, set_settings) = signal(load_settings());
    let (save_status, set_save_status) = signal(String::new());

    let save = move |event: web_sys::SubmitEvent| {
        event.prevent_default();
        let current = settings.get_untracked();
        let result = save_settings(&current);
        match result {
            Ok(()) => {
                locale.set_german(current.culture == "de");
                if let Some(root) = web_sys::window()
                    .and_then(|window| window.document())
                    .and_then(|document| document.document_element())
                {
                    let _ = root.set_attribute("lang", &current.culture);
                }
                set_save_status.set(translate(
                    locale,
                    "Settings saved on this device.",
                    "Einstellungen wurden auf diesem Gerät gespeichert.",
                ));
            }
            Err(error) => {
                web_sys::console::error_1(&error);
                set_save_status.set(translate(
                    locale,
                    "Could not save settings in this browser.",
                    "Einstellungen konnten in diesem Browser nicht gespeichert werden.",
                ));
            }
        }
    };

    view! {
        <section class="settings-page" aria-labelledby="settings-title">
            <p class="eyebrow">{text(locale, "Preferences", "Einstellungen")}</p>
            <h1 id="settings-title">{text(locale, "Settings", "Einstellungen")}</h1>
            <form class="settings-form" on:submit=save>
                <label class="settings-control">
                    <span>{text(locale, "Language", "Sprache")}</span>
                    <select
                        prop:value=move || settings.get().culture
                        on:change=move |event| {
                            let value = event_target_value(&event);
                            locale.set_german(value == "de");
                            set_settings.update(|settings| settings.culture = value);
                            set_save_status.set(String::new());
                        }
                    >
                        <option value="en">"English"</option>
                        <option value="de">"Deutsch"</option>
                    </select>
                </label>

                <label class="settings-check">
                    <input
                        type="checkbox"
                        prop:checked=move || settings.get().show_throw_names
                        on:change=move |event| {
                            set_settings.update(|settings| settings.show_throw_names = event_target_checked(&event));
                            set_save_status.set(String::new());
                        }
                    />
                    <span>{text(locale, "Show throw names", "Wurfnamen anzeigen")}</span>
                </label>

                <label class="settings-control">
                    <span>{text(locale, "Throw display in details", "Wurfdarstellung in Details")}</span>
                    <select
                        prop:value=move || settings.get().throw_display_mode
                        on:change=move |event| {
                            let value = event_target_value(&event);
                            set_settings.update(|settings| settings.throw_display_mode = value);
                            set_save_status.set(String::new());
                        }
                    >
                        <option value="Local">{text(locale, "Local", "Lokal")}</option>
                        <option value="Global">{text(locale, "Global", "Global")}</option>
                        <option value="Name">{text(locale, "Names", "Namen")}</option>
                    </select>
                </label>

                <label class="settings-control">
                    <span>{text(locale, "Maximum throw height (1–50)", "Maximale Wurfhöhe (1–50)")}</span>
                    <input
                        type="number"
                        min=MIN_HEIGHT
                        max=MAX_HEIGHT
                        step="1"
                        inputmode="numeric"
                        prop:value=move || settings.get().max_height
                        on:change=move |event| {
                            if let Ok(value) = event_target_value(&event).parse::<i32>() {
                                set_settings.update(|settings| settings.max_height = value.clamp(MIN_HEIGHT, MAX_HEIGHT));
                                set_save_status.set(String::new());
                            }
                        }
                    />
                </label>

                <label class="settings-check">
                    <input
                        type="checkbox"
                        prop:checked=move || settings.get().show_pass_destinations
                        on:change=move |event| {
                            set_settings.update(|settings| settings.show_pass_destinations = event_target_checked(&event));
                            set_save_status.set(String::new());
                        }
                    />
                    <span>{text(locale, "Show pass destinations", "Passziele anzeigen")}</span>
                </label>

                <button class="generate-button" type="submit">{text(locale, "Save settings", "Einstellungen speichern")}</button>
                <p class="settings-save-status" role="status" aria-live="polite">{move || save_status.get()}</p>
            </form>
        </section>
    }
}

fn load_settings() -> Settings {
    web_sys::window()
        .and_then(|window| window.local_storage().ok().flatten())
        .and_then(|storage| storage.get_item("settings").ok().flatten())
        .and_then(|json| serde_json::from_str::<Settings>(&json).ok())
        .map(|mut settings| {
            settings.max_height = settings.max_height.clamp(MIN_HEIGHT, MAX_HEIGHT);
            if settings.culture != "de" {
                settings.culture = "en".into();
            }
            if !["Local", "Global", "Name"].contains(&settings.throw_display_mode.as_str()) {
                settings.throw_display_mode = "Global".into();
            }
            settings
        })
        .unwrap_or_default()
}

pub fn current_culture() -> String {
    load_settings().culture
}

pub fn max_throw_height() -> i32 {
    load_settings().max_height.clamp(MIN_HEIGHT, MAX_HEIGHT)
}

fn save_settings(settings: &Settings) -> Result<(), wasm_bindgen::JsValue> {
    let json = serde_json::to_string(settings)
        .map_err(|error| wasm_bindgen::JsValue::from_str(&error.to_string()))?;
    let storage = web_sys::window()
        .ok_or_else(|| wasm_bindgen::JsValue::from_str("window is unavailable"))?
        .local_storage()?
        .ok_or_else(|| wasm_bindgen::JsValue::from_str("localStorage is unavailable"))?;
    storage.set_item("settings", &json)
}
