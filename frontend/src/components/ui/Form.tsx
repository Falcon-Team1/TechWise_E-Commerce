import { forwardRef, useId } from 'react';
import type {
  InputHTMLAttributes,
  ReactNode,
  SelectHTMLAttributes,
  TextareaHTMLAttributes,
} from 'react';
import { cx } from '../../lib/cx';
import styles from './ui.module.css';

export const Input = forwardRef<HTMLInputElement, InputHTMLAttributes<HTMLInputElement>>(
  function Input({ className, ...rest }, ref) {
    return <input ref={ref} className={cx(styles.input, className)} {...rest} />;
  },
);

export const Select = forwardRef<HTMLSelectElement, SelectHTMLAttributes<HTMLSelectElement>>(
  function Select({ className, children, ...rest }, ref) {
    return (
      <select ref={ref} className={cx(styles.select, className)} {...rest}>
        {children}
      </select>
    );
  },
);

export const Textarea = forwardRef<HTMLTextAreaElement, TextareaHTMLAttributes<HTMLTextAreaElement>>(
  function Textarea({ className, ...rest }, ref) {
    return <textarea ref={ref} className={cx(styles.textarea, className)} {...rest} />;
  },
);

interface FieldMessagesProps {
  fieldId: string;
  hint?: ReactNode;
  error?: string;
}

function FieldMessages({ fieldId, hint, error }: FieldMessagesProps) {
  return (
    <>
      {hint ? (
        <p className={styles.fieldHint} id={`${fieldId}-hint`}>
          {hint}
        </p>
      ) : null}
      {error ? (
        <p className={styles.fieldError} id={`${fieldId}-error`} role="alert">
          {error}
        </p>
      ) : null}
    </>
  );
}

function describedBy(
  fieldId: string,
  hint: ReactNode | undefined,
  error: string | undefined,
  existing: string | undefined,
): string | undefined {
  const ids = [existing, hint ? `${fieldId}-hint` : null, error ? `${fieldId}-error` : null].filter(
    Boolean,
  );

  return ids.length > 0 ? ids.join(' ') : undefined;
}

function FieldLabel({
  fieldId,
  label,
  required,
}: {
  fieldId: string;
  label: ReactNode;
  required?: boolean;
}) {
  return (
    <label className={styles.fieldLabel} htmlFor={fieldId}>
      {label}
      {required ? (
        <span className={styles.fieldRequired} aria-hidden="true">
          *
        </span>
      ) : null}
    </label>
  );
}

export interface TextFieldProps
  extends Omit<InputHTMLAttributes<HTMLInputElement>, 'id'> {
  label: string;
  hint?: ReactNode;
  error?: string;
  id?: string;
  containerClassName?: string;
}

export function TextField({
  label,
  hint,
  error,
  id,
  containerClassName,
  required,
  className,
  ...rest
}: TextFieldProps) {
  const generatedId = useId();
  const fieldId = id ?? generatedId;

  return (
    <div className={cx(styles.field, containerClassName)}>
      <FieldLabel fieldId={fieldId} label={label} required={required} />
      <Input
        id={fieldId}
        required={required}
        className={className}
        aria-invalid={error ? true : undefined}
        aria-describedby={describedBy(fieldId, hint, error, rest['aria-describedby'])}
        {...rest}
      />
      <FieldMessages fieldId={fieldId} hint={hint} error={error} />
    </div>
  );
}

export interface SelectFieldProps
  extends Omit<SelectHTMLAttributes<HTMLSelectElement>, 'id'> {
  label: string;
  hint?: ReactNode;
  error?: string;
  id?: string;
  containerClassName?: string;
  children: ReactNode;
}

export function SelectField({
  label,
  hint,
  error,
  id,
  containerClassName,
  required,
  className,
  children,
  ...rest
}: SelectFieldProps) {
  const generatedId = useId();
  const fieldId = id ?? generatedId;

  return (
    <div className={cx(styles.field, containerClassName)}>
      <FieldLabel fieldId={fieldId} label={label} required={required} />
      <Select
        id={fieldId}
        required={required}
        className={className}
        aria-invalid={error ? true : undefined}
        aria-describedby={describedBy(fieldId, hint, error, rest['aria-describedby'])}
        {...rest}
      >
        {children}
      </Select>
      <FieldMessages fieldId={fieldId} hint={hint} error={error} />
    </div>
  );
}

export interface TextareaFieldProps
  extends Omit<TextareaHTMLAttributes<HTMLTextAreaElement>, 'id'> {
  label: string;
  hint?: ReactNode;
  error?: string;
  id?: string;
  containerClassName?: string;
}

export function TextareaField({
  label,
  hint,
  error,
  id,
  containerClassName,
  required,
  className,
  ...rest
}: TextareaFieldProps) {
  const generatedId = useId();
  const fieldId = id ?? generatedId;

  return (
    <div className={cx(styles.field, containerClassName)}>
      <FieldLabel fieldId={fieldId} label={label} required={required} />
      <Textarea
        id={fieldId}
        required={required}
        className={className}
        aria-invalid={error ? true : undefined}
        aria-describedby={describedBy(fieldId, hint, error, rest['aria-describedby'])}
        {...rest}
      />
      <FieldMessages fieldId={fieldId} hint={hint} error={error} />
    </div>
  );
}

export interface CheckboxFieldProps
  extends Omit<InputHTMLAttributes<HTMLInputElement>, 'type' | 'id'> {
  label: ReactNode;
  hint?: string;
  id?: string;
}

export function CheckboxField({ label, hint, id, className, ...rest }: CheckboxFieldProps) {
  const generatedId = useId();
  const fieldId = id ?? generatedId;

  return (
    <label className={cx(styles.checkboxField, className)} htmlFor={fieldId}>
      <input id={fieldId} type="checkbox" className={styles.checkbox} {...rest} />
      <span>
        {label}
        {hint ? (
          <span className={styles.fieldHint} style={{ display: 'block' }}>
            {hint}
          </span>
        ) : null}
      </span>
    </label>
  );
}
