package io.github.klukvalab.winui.xaml

/** Secure, namespace-aware XAML parser implemented for each supported platform. */
expect object XamlParser {
    fun parse(source: String): XamlDocument
}
\n