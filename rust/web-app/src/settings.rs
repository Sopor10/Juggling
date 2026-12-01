use crate::i18n::{text, translate, use_locale};
use leptos::prelude::*;
use serde::{Deserialize, Serialize};
use wasm_bindgen::prelude::*;
use wasm_bindgen_futures::{JsFuture, spawn_local};

#[wasm_bindgen]
extern "C" {
    #[wasm_bindgen(js_namespace = window, js_name = pwaCheckForUpdates)]
    fn check_for_updates() -> js_sys::Promise;

    #[wasm_bindgen(js_namespace = window, js_name = pwaApplyUpdate)]
    fn apply_update() -> js_sys::Promise;
}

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
    let (update_status, set_update_status) = signal(String::new());
    let (update_available, set_update_available) = signal(false);
    let (update_checking, set_update_checking) = signal(false);

    let check_updates = move |_| {
        set_update_checking.set(true);
        set_update_status.set(String::new());
        set_update_available.set(false);
        spawn_local(async move {
            match JsFuture::from(check_for_updates()).await {
                Ok(result) => {
                    let status = js_sys::Reflect::get(&result, &JsValue::from_str("status"))
                        .ok()
                        .and_then(|value| value.as_string())
                        .unwrap_or_else(|| "CheckFailed".into());
                    let available = status == "UpdateAvailable";
                    set_update_available.set(available);
                    set_update_status.set(match status.as_str() {
                        "UpToDate" => {
                            translate(locale, "App is up to date.", "Die App ist aktuell.")
                        }
                        "UpdateAvailable" => translate(
                            locale,
                            "An update is ready to install.",
                            "Ein Update kann installiert werden.",
                        ),
                        "Unsupported" => translate(
                            locale,
                            "Updates are not available in this browser.",
                            "Updates sind in diesem Browser nicht verfügbar.",
                        ),
                        _ => {
                            let message =
                                js_sys::Reflect::get(&result, &JsValue::from_str("message"))
                                    .ok()
                                    .and_then(|value| value.as_string());
                            message.unwrap_or_else(|| {
                                translate(
                                    locale,
                                    "Could not check for updates.",
                                    "Updates konnten nicht geprüft werden.",
                                )
                            })
                        }
                    });
                }
                Err(error) => {
                    set_update_status.set(error.as_string().unwrap_or_else(|| {
                        translate(
                            locale,
                            "Could not check for updates.",
                            "Updates konnten nicht geprüft werden.",
                        )
                    }));
                }
            }
            set_update_checking.set(false);
        });
    };

    let apply_updates = move |_| {
        set_update_status.set(translate(
            locale,
            "Installing update; the app will reload.",
            "Update wird installiert; die App wird neu geladen.",
        ));
        spawn_local(async move {
            if let Err(error) = JsFuture::from(apply_update()).await {
                set_update_status.set(error.as_string().unwrap_or_else(|| {
                    translate(
                        locale,
                        "Could not apply the update.",
                        "Das Update konnte nicht installiert werden.",
                    )
                }));
            }
        });
    };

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

                <label class="settings-check">
                    <input
                        type="checkbox"
                        prop:checked=move || settings.get().show_throwing_hands
                        on:change=move |event| {
                            set_settings.update(|settings| settings.show_throwing_hands = event_target_checked(&event));
                            set_save_status.set(String::new());
                        }
                    />
                    <span>{text(locale, "Show throwing hands", "Wurfhand anzeigen")}</span>
                </label>

                <button class="generate-button" type="submit">{text(locale, "Save settings", "Einstellungen speichern")}</button>
                <p class="settings-save-status" role="status" aria-live="polite">{move || save_status.get()}</p>
            </form>
            <section class="settings-update-section" aria-labelledby="settings-updates-title">
                <h2 id="settings-updates-title">{text(locale, "App updates", "App-Updates")}</h2>
                <p>{text(locale, "Check for a newer version of the app. Updates are installed only after you confirm.", "Prüfe, ob eine neuere App-Version verfügbar ist. Updates werden erst nach deiner Bestätigung installiert.")}</p>
                <div class="settings-update-actions">
                    <button class="settings-secondary-button" type="button" disabled=move || update_checking.get() on:click=check_updates>
                        {move || if update_checking.get() { translate(locale, "Checking…", "Wird geprüft…") } else { translate(locale, "Check for updates", "Nach Updates suchen") }}
                    </button>
                    {move || if update_available.get() {
                        view! { <button class="generate-button" type="button" on:click=apply_updates>{text(locale, "Install update and reload", "Update installieren und neu laden")}</button> }.into_any()
                    } else { view! { <span></span> }.into_any() }}
                </div>
                <p class="settings-save-status" role="status" aria-live="polite">{move || update_status.get()}</p>
            </section>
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

pub fn show_throwing_hands() -> bool {
    load_settings().show_throwing_hands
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
