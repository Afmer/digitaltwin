using System;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Хранит заголовок, значок, оформление и разделы приветственного документа шаблона Unity.</summary>
public class Readme : ScriptableObject
{
    public StyleSheet commonStyle;
    public StyleSheet darkStyle;
    public StyleSheet lightStyle;
    public Texture2D icon;
    public string title;
    public Section[] sections;

    /// <summary>Описывает один раздел документа с заголовком, текстом и необязательной ссылкой.</summary>
    [Serializable]
    public class Section
    {
        public string heading, text, linkText, url;
    }
}
