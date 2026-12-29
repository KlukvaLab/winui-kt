using System.ComponentModel;
using System.Reflection;
namespace Wcl.Runtime;
/// <summary>A one-way binding to one public readable property on the effective DataContext.</summary>
public sealed class WclBindingExpression : IDisposable
{
    private readonly FrameworkElement _target; private readonly string _path; private readonly Action<object?> _apply;
    private object? _source; private INotifyPropertyChanged? _notifyingSource; private bool _disposed;
    private WclBindingExpression(FrameworkElement target,string path,Action<object?> apply)
    { _target=target;_path=path;_apply=apply;_target.DataContextChanged+=OnDataContextChanged;RefreshSource(); }
    public static WclBindingExpression Bind(FrameworkElement target,string path,Action<object?> apply)
    {
        ArgumentNullException.ThrowIfNull(target);ArgumentException.ThrowIfNullOrWhiteSpace(path);ArgumentNullException.ThrowIfNull(apply);
        if (!(char.IsLetter(path[0])||path[0]=='_')||path.Skip(1).Any(c=>!(char.IsLetterOrDigit(c)||c=='_'))) throw new ArgumentException("Only a single simple property name is supported.",nameof(path));
        var expression = new WclBindingExpression(target,path,apply);
        target.RegisterBinding(expression);
        return expression;
    }
    public void Dispose()
    { if(_disposed)return;_disposed=true;_target.DataContextChanged-=OnDataContextChanged;if(_notifyingSource is not null)_notifyingSource.PropertyChanged-=OnSourcePropertyChanged;_notifyingSource=null;_source=null;_target.UnregisterBinding(this); }
    private void OnDataContextChanged(object? sender,WclDataContextChangedEventArgs args)=>RefreshSource();
    private void RefreshSource()
    { if(_notifyingSource is not null)_notifyingSource.PropertyChanged-=OnSourcePropertyChanged;_source=_target.DataContext;_notifyingSource=_source as INotifyPropertyChanged;if(_notifyingSource is not null)_notifyingSource.PropertyChanged+=OnSourcePropertyChanged;UpdateTarget(); }
    private void OnSourcePropertyChanged(object? sender,PropertyChangedEventArgs args)
    { if(string.IsNullOrEmpty(args.PropertyName)||string.Equals(args.PropertyName,_path,StringComparison.Ordinal))UpdateTarget(); }
    private void UpdateTarget()
    { if(_disposed||_source is null){_apply(null);return;}var property=_source.GetType().GetProperty(_path,BindingFlags.Instance|BindingFlags.Public);if(property is null||property.GetMethod is null||!property.GetMethod.IsPublic||property.GetIndexParameters().Length!=0){_apply(null);return;}_apply(property.GetValue(_source)); }
}
